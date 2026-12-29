using VoresFamilie.Domain;

namespace VoresFamilie.Application;

public interface IRewardRepository
{
    Task<IReadOnlyList<Reward>> GetRewardsAsync(Guid familyId, CancellationToken ct = default);
    Task<Reward?> GetRewardAsync(Guid id, CancellationToken ct = default);
    Task AddRewardAsync(Reward reward, CancellationToken ct = default);
    /// <summary>Also removes the saving goals that point at it.</summary>
    Task RemoveRewardAsync(Reward reward, CancellationToken ct = default);

    Task<IReadOnlyList<Redemption>> GetRedemptionsAsync(Guid familyId, CancellationToken ct = default);
    Task<Redemption?> GetRedemptionAsync(Guid id, CancellationToken ct = default);
    Task AddRedemptionAsync(Redemption redemption, CancellationToken ct = default);

    Task<SavingGoal?> GetGoalAsync(Guid memberId, CancellationToken ct = default);
    Task AddGoalAsync(SavingGoal goal, CancellationToken ct = default);
    Task RemoveGoalAsync(SavingGoal goal, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}

public sealed record RewardDto(Guid Id, string Name, string Icon, int Price, bool IsActive);

public sealed record SaveRewardRequest(string Name, string? Icon, int Price, bool IsActive = true);

public sealed record RedemptionDto(Guid Id, Guid MemberId, string MemberName, string Name, string Icon, int Price,
    RedemptionStatus Status, DateTimeOffset RequestedAt);

/// <summary>Balance and GoalRewardId are only set for a child. Redemptions: a child's own, or for adults everyone's.</summary>
public sealed record RewardOverviewDto(bool CanManage, int? Balance, Guid? GoalRewardId,
    IReadOnlyList<RewardDto> Rewards, IReadOnlyList<RedemptionDto> Redemptions);

public sealed record SetGoalRequest(Guid? RewardId);

public sealed record DecideRedemptionRequest(bool Approve);

public sealed class RewardService(IFamilyRepository families, IRewardRepository rewards, IPointRepository points,
    RewardNotifier notifier, IClock clock)
{
    public const int DecidedShown = 20;

    public async Task<RewardOverviewDto> GetAsync(string userId, CancellationToken ct = default)
    {
        var (family, me) = await LoadAsync(userId, ct);
        var manage = PointRules.CanManage(me);
        var child = PointRules.CanEarn(me);

        var list = (await rewards.GetRewardsAsync(family.Id, ct))
            .Where(r => manage || r.IsActive)
            .OrderBy(r => r.Price).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var mine = (await rewards.GetRedemptionsAsync(family.Id, ct)).Where(r => manage || r.MemberId == me.Id)
            .OrderByDescending(r => r.RequestedAt).ToList();
        var shown = mine.Where(r => r.Status == RedemptionStatus.Pending)
            .Concat(mine.Where(r => r.Status != RedemptionStatus.Pending).Take(DecidedShown))
            .Select(r => new RedemptionDto(r.Id, r.MemberId, NameOf(family, r.MemberId), r.Name, r.Icon, r.Price, r.Status, r.RequestedAt))
            .ToList();

        var goal = child ? (await rewards.GetGoalAsync(me.Id, ct))?.RewardId : null;
        return new RewardOverviewDto(manage,
            child ? await BalanceAsync(family.Id, me.Id, ct) : null,
            list.Any(r => r.Id == goal) ? goal : null, // a paused reward is no longer a goal to show
            list.Select(ToDto).ToList(), shown);
    }

    public async Task<RewardDto> CreateAsync(string userId, SaveRewardRequest r, CancellationToken ct = default)
    {
        var (family, me) = await LoadAsync(userId, ct);
        RequireManager(me);
        var reward = Reward.Create(family.Id, r.Name, r.Icon, r.Price, r.IsActive);
        await rewards.AddRewardAsync(reward, ct);
        await rewards.SaveChangesAsync(ct);
        return ToDto(reward);
    }

    public async Task<RewardDto> UpdateAsync(string userId, Guid id, SaveRewardRequest r, CancellationToken ct = default)
    {
        var (family, me) = await LoadAsync(userId, ct);
        RequireManager(me);
        var reward = await GetOwnAsync(family, id, ct);
        reward.Apply(r.Name, r.Icon, r.Price, r.IsActive);
        await rewards.SaveChangesAsync(ct);
        return ToDto(reward);
    }

    public async Task DeleteAsync(string userId, Guid id, CancellationToken ct = default)
    {
        var (family, me) = await LoadAsync(userId, ct);
        RequireManager(me);
        await rewards.RemoveRewardAsync(await GetOwnAsync(family, id, ct), ct);
        await rewards.SaveChangesAsync(ct);
    }

    /// <summary>A child picks (or drops) the reward to save up for.</summary>
    public async Task SetGoalAsync(string userId, Guid? rewardId, CancellationToken ct = default)
    {
        var (family, me) = await LoadAsync(userId, ct);
        RequireChild(me);
        var goal = await rewards.GetGoalAsync(me.Id, ct);
        if (rewardId is not { } id)
        {
            if (goal is not null) await rewards.RemoveGoalAsync(goal, ct);
        }
        else
        {
            await GetActiveAsync(family, id, ct);
            if (goal is null) await rewards.AddGoalAsync(SavingGoal.Create(family.Id, me.Id, id), ct);
            else goal.ChangeTo(id);
        }
        await rewards.SaveChangesAsync(ct);
    }

    /// <summary>Asks for a reward. The points are taken at once, so they cannot be spent twice.</summary>
    public async Task RedeemAsync(string userId, Guid rewardId, CancellationToken ct = default)
    {
        var (family, me) = await LoadAsync(userId, ct);
        RequireChild(me);
        var reward = await GetActiveAsync(family, rewardId, ct);
        if ((await rewards.GetRedemptionsAsync(family.Id, ct))
            .Any(r => r.MemberId == me.Id && r.RewardId == rewardId && r.Status == RedemptionStatus.Pending))
            throw new DomainException("Du venter allerede på svar på den belønning.");
        if (await BalanceAsync(family.Id, me.Id, ct) < reward.Price) throw new DomainException("Du har ikke point nok endnu.");

        var request = Redemption.Request(reward, me.Id, clock.UtcNow);
        await rewards.AddRedemptionAsync(request, ct);
        await points.AddAsync(PointEntry.Create(family.Id, me.Id, -reward.Price, FamilyClock.Today(clock), PointSource.Redemption,
            PointKey(request.Id), reward.Name, me.Id, clock.UtcNow), ct);
        await rewards.SaveChangesAsync(ct);
        // Sent after saving; the request stands even if no phone could be reached.
        await notifier.RequestedAsync(family, me.DisplayName, request, CancellationToken.None);
    }

    public async Task DecideAsync(string userId, Guid redemptionId, bool approve, CancellationToken ct = default)
    {
        var (family, me) = await LoadAsync(userId, ct);
        RequireManager(me);
        var request = await rewards.GetRedemptionAsync(redemptionId, ct);
        if (request is null || request.FamilyId != family.Id) throw new NotFoundException("Anmodningen findes ikke.");
        request.Decide(approve, me.Id, clock.UtcNow);
        if (!approve) await points.WithdrawAsync(family.Id, PointKey(request.Id), ct);
        await rewards.SaveChangesAsync(ct);
    }

    private static string PointKey(Guid redemptionId) => $"redemption:{redemptionId}";

    private async Task<int> BalanceAsync(Guid familyId, Guid memberId, CancellationToken ct) =>
        (await points.GetAsync(familyId, memberId, ct)).Where(e => !e.IsRevoked).Sum(e => e.Amount);

    private async Task<Reward> GetOwnAsync(Family family, Guid id, CancellationToken ct)
    {
        var reward = await rewards.GetRewardAsync(id, ct);
        if (reward is null || reward.FamilyId != family.Id) throw new NotFoundException("Belønningen findes ikke.");
        return reward;
    }

    private async Task<Reward> GetActiveAsync(Family family, Guid id, CancellationToken ct)
    {
        var reward = await GetOwnAsync(family, id, ct);
        return reward.IsActive ? reward : throw new NotFoundException("Belønningen findes ikke.");
    }

    private async Task<(Family, FamilyMember)> LoadAsync(string userId, CancellationToken ct)
    {
        var family = await families.GetByUserAsync(userId, ct) ?? throw new NotFoundException("Du er ikke medlem af en familie.");
        return (family, family.FindMemberByUser(userId)!);
    }

    private static void RequireManager(FamilyMember me)
    {
        if (!PointRules.CanManage(me)) throw new ForbiddenException("Kun voksne kan styre belønninger.");
    }

    private static void RequireChild(FamilyMember me)
    {
        if (!PointRules.CanEarn(me)) throw new ForbiddenException("Kun børn kan spare op og indløse.");
    }

    private static string NameOf(Family family, Guid memberId) =>
        family.Members.FirstOrDefault(m => m.Id == memberId)?.DisplayName ?? "Tidligere medlem";

    private static RewardDto ToDto(Reward r) => new(r.Id, r.Name, r.Icon, r.Price, r.IsActive);
}

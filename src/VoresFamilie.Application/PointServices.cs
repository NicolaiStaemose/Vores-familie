using VoresFamilie.Domain;

namespace VoresFamilie.Application;

public interface IPointRepository
{
    Task<IReadOnlyList<PointEntry>> GetAsync(Guid familyId, Guid memberId, CancellationToken ct = default);
    Task<PointEntry?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<PointEntry?> FindBySourceAsync(Guid familyId, string sourceKey, CancellationToken ct = default);
    Task AddAsync(PointEntry entry, CancellationToken ct = default);
    Task RemoveAsync(PointEntry entry, CancellationToken ct = default);
    Task<IReadOnlyList<StreakDay>> GetStreakDaysAsync(Guid memberId, CancellationToken ct = default);
    Task AddStreakDayAsync(StreakDay day, CancellationToken ct = default);
    Task RemoveStreakDayAsync(StreakDay day, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public sealed record PointEntryDto(Guid Id, int Amount, DateOnly Date, PointSource Source, string Note, string? CreatedByName, bool IsRevoked);

/// <summary>History holds the newest lines only; the balance counts them all.</summary>
public sealed record PointAccountDto(Guid MemberId, string MemberName, int Balance, bool CanManage, IReadOnlyList<PointEntryDto> History,
    RewardDto? Goal = null, StreakDto? Streak = null);

/// <summary>FreeDayUsed: a day was missed within the last week, so the next miss breaks the row.</summary>
public sealed record StreakDto(int Days, int DaysToBonus, int Bonus, bool FreeDayUsed);

public sealed record GivePraiseRequest(Guid MemberId, int Points, string Note);

public sealed class PointService(IFamilyRepository families, IPointRepository points, IRewardRepository rewards, IChecklistRepository checklist, IClock clock)
{
    public const int HistoryLength = 30;

    public async Task<PointAccountDto> GetAccountAsync(string userId, Guid? memberId, CancellationToken ct = default)
    {
        var (family, me) = await LoadAsync(userId, ct);
        var target = Child(family, memberId ?? me.Id);
        if (!PointRules.CanView(me, target.Id)) throw new ForbiddenException("Du må kun se dine egne point.");
        return await AccountAsync(family, me, target, ct);
    }

    public async Task<PointAccountDto> GivePraiseAsync(string userId, GivePraiseRequest r, CancellationToken ct = default)
    {
        var (family, me) = await LoadAsync(userId, ct);
        RequireManager(me);
        var target = Child(family, r.MemberId);
        if (r.Points < 1 || r.Points > PointRules.Max) throw new DomainException($"Vælg mellem 1 og {PointRules.Max} point.");
        if (string.IsNullOrWhiteSpace(r.Note)) throw new DomainException("Skriv hvad rosen er for.");
        await points.AddAsync(PointEntry.Create(family.Id, target.Id, r.Points, FamilyClock.Today(clock), PointSource.Praise,
            $"praise:{Guid.NewGuid()}", r.Note.Trim(), me.Id, clock.UtcNow), ct);
        await points.SaveChangesAsync(ct);
        return await AccountAsync(family, me, target, ct);
    }

    public async Task RevokeAsync(string userId, Guid entryId, CancellationToken ct = default)
    {
        var (family, me) = await LoadAsync(userId, ct);
        RequireManager(me);
        var entry = await points.GetByIdAsync(entryId, ct);
        if (entry is null || entry.FamilyId != family.Id) throw new NotFoundException("Posteringen findes ikke.");
        if (entry.Source == PointSource.Redemption) throw new DomainException("Afvis anmodningen under Belønninger i stedet.");
        entry.Revoke();
        await points.SaveChangesAsync(ct);
    }

    private async Task<PointAccountDto> AccountAsync(Family family, FamilyMember me, FamilyMember target, CancellationToken ct)
    {
        var entries = await points.GetAsync(family.Id, target.Id, ct);
        var history = entries.OrderByDescending(e => e.CreatedAt).Take(HistoryLength)
            .Select(e => new PointEntryDto(e.Id, e.Amount, e.Date, e.Source, e.Note,
                family.Members.FirstOrDefault(m => m.Id == e.CreatedByMemberId)?.DisplayName, e.IsRevoked))
            .ToList();
        return new PointAccountDto(target.Id, target.DisplayName, entries.Where(e => !e.IsRevoked).Sum(e => e.Amount),
            PointRules.CanManage(me), history, await GoalAsync(family.Id, target.Id, ct),
            await StreakAsync(family.Id, target.Id, ct));
    }

    private async Task<RewardDto?> GoalAsync(Guid familyId, Guid memberId, CancellationToken ct) =>
        await rewards.GetGoalAsync(memberId, ct) is { } goal
        && await rewards.GetRewardAsync(goal.RewardId, ct) is { IsActive: true } reward && reward.FamilyId == familyId
            ? new RewardDto(reward.Id, reward.Name, reward.Icon, reward.Price, reward.IsActive)
            : null;

    // Only shown to children who have routines, or who have had a row going.
    private async Task<StreakDto?> StreakAsync(Guid familyId, Guid memberId, CancellationToken ct)
    {
        var days = await points.GetStreakDaysAsync(memberId, ct);
        var routines = (await checklist.GetItemsAsync(familyId, ct)).Where(i => i.Kind == ChecklistKind.Routine && i.MemberId == memberId).ToList();
        if (days.Count == 0 && routines.Count == 0) return null;
        var streak = StreakRules.Calculate(days.Select(d => d.Date).ToHashSet(), date => routines.Any(r => r.IsDueOn(date)), FamilyClock.Today(clock));
        return new StreakDto(streak.Days, streak.DaysToBonus, StreakRules.Bonus, streak.FreeDayUsed);
    }

    private static FamilyMember Child(Family family, Guid memberId)
    {
        var member = family.Members.FirstOrDefault(m => m.Id == memberId) ?? throw new NotFoundException("Medlemmet findes ikke.");
        return PointRules.CanEarn(member) ? member : throw new NotFoundException("Kun børn samler point.");
    }

    private async Task<(Family, FamilyMember)> LoadAsync(string userId, CancellationToken ct)
    {
        var family = await families.GetByUserAsync(userId, ct) ?? throw new NotFoundException("Du er ikke medlem af en familie.");
        return (family, family.FindMemberByUser(userId)!);
    }

    private static void RequireManager(FamilyMember me)
    {
        if (!PointRules.CanManage(me)) throw new ForbiddenException("Kun voksne kan give og fjerne point.");
    }
}

/// <summary>Books and withdraws the points that follow from ticking things off. The caller saves.</summary>
internal static class PointLedger
{
    public static async Task AwardAsync(this IPointRepository points, Family family, Guid memberId, int amount, DateOnly date,
        PointSource source, string sourceKey, string note, Guid actorId, IClock clock, CancellationToken ct)
    {
        var member = family.Members.FirstOrDefault(m => m.Id == memberId);
        if (member is null || !PointRules.CanEarn(member) || amount <= 0) return;
        if (await points.FindBySourceAsync(family.Id, sourceKey, ct) is not null) return;
        await points.AddAsync(PointEntry.Create(family.Id, memberId, amount, date, source, sourceKey, note, actorId, clock.UtcNow), ct);
    }

    /// <summary>A revoked line stays, so that ticking again does not undo the adult's decision.</summary>
    public static async Task WithdrawAsync(this IPointRepository points, Guid familyId, string sourceKey, CancellationToken ct)
    {
        if (await points.FindBySourceAsync(familyId, sourceKey, ct) is { IsRevoked: false } entry)
            await points.RemoveAsync(entry, ct);
    }
}

using VoresFamilie.Application;
using VoresFamilie.Domain;

namespace VoresFamilie.Application.Tests;

internal sealed class MemRewards : IRewardRepository
{
    public List<Reward> Rewards { get; } = [];
    public List<Redemption> Redemptions { get; } = [];
    public List<SavingGoal> Goals { get; } = [];
    public Task<IReadOnlyList<Reward>> GetRewardsAsync(Guid familyId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Reward>>(Rewards.Where(r => r.FamilyId == familyId).ToList());
    public Task<Reward?> GetRewardAsync(Guid id, CancellationToken ct = default) => Task.FromResult(Rewards.FirstOrDefault(r => r.Id == id));
    public Task AddRewardAsync(Reward r, CancellationToken ct = default) { Rewards.Add(r); return Task.CompletedTask; }
    public Task RemoveRewardAsync(Reward r, CancellationToken ct = default)
    {
        Rewards.Remove(r);
        Goals.RemoveAll(g => g.RewardId == r.Id);
        return Task.CompletedTask;
    }
    public Task<IReadOnlyList<Redemption>> GetRedemptionsAsync(Guid familyId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Redemption>>(Redemptions.Where(r => r.FamilyId == familyId).ToList());
    public Task<Redemption?> GetRedemptionAsync(Guid id, CancellationToken ct = default) => Task.FromResult(Redemptions.FirstOrDefault(r => r.Id == id));
    public Task AddRedemptionAsync(Redemption r, CancellationToken ct = default) { Redemptions.Add(r); return Task.CompletedTask; }
    public Task<SavingGoal?> GetGoalAsync(Guid memberId, CancellationToken ct = default) => Task.FromResult(Goals.FirstOrDefault(g => g.MemberId == memberId));
    public Task AddGoalAsync(SavingGoal g, CancellationToken ct = default) { Goals.Add(g); return Task.CompletedTask; }
    public Task RemoveGoalAsync(SavingGoal g, CancellationToken ct = default) { Goals.Remove(g); return Task.CompletedTask; }
    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
}

public class RewardServiceTests
{
    private sealed class Setup
    {
        public HouseEnv Env { get; } = new();
        public MemRewards Repo { get; } = new();
        public MemPush Push { get; } = new();
        public FakePushSender Sender { get; } = new();
        public RewardService Rewards { get; }
        public PointService Points { get; }

        public Setup()
        {
            Rewards = new RewardService(Env.Base.Families, Repo, Env.Points, new RewardNotifier(Push, Sender), Env.Base.Time);
            Points = new PointService(Env.Base.Families, Env.Points, Repo, new MemChecklist(), Env.Base.Time);
        }

        public Task<RewardDto> AddAsync(int price = 20, string name = "Vælg aftensmaden", bool active = true) =>
            Rewards.CreateAsync(HouseEnv.Admin, new SaveRewardRequest(name, null, price, active));

        public Task GiveAsync(int points) => Points.GivePraiseAsync(HouseEnv.Admin, new GivePraiseRequest(Env.ChildId, points, "Flot"));

        public async Task<int> BalanceAsync() => (await Rewards.GetAsync(HouseEnv.Child)).Balance!.Value;
    }

    [Fact]
    public async Task Redeeming_tells_the_adults_phones_but_not_the_childs()
    {
        var s = new Setup();
        foreach (var (user, device) in new[] { (HouseEnv.Admin, "https://push.test/adult"), (HouseEnv.Child, "https://push.test/child") })
            s.Push.Subscriptions.Add(PushSubscription.Create(user, device, "key", "auth", s.Env.Base.Time.UtcNow));
        var reward = await s.AddAsync(price: 20);
        await s.GiveAsync(20);

        await s.Rewards.RedeemAsync(HouseEnv.Child, reward.Id);

        var (target, message) = Assert.Single(s.Sender.Sent);
        Assert.Equal("https://push.test/adult", target.Endpoint);
        Assert.Equal("/beloninger", message.Url);
        Assert.Contains("20 point", message.Body);
    }

    [Fact]
    public async Task Redeeming_takes_the_points_and_approval_keeps_them()
    {
        var s = new Setup();
        var reward = await s.AddAsync(price: 20);
        await s.GiveAsync(30);

        await s.Rewards.RedeemAsync(HouseEnv.Child, reward.Id);
        Assert.Equal(10, await s.BalanceAsync());

        var pending = (await s.Rewards.GetAsync(HouseEnv.Admin)).Redemptions.Single();
        await s.Rewards.DecideAsync(HouseEnv.Admin, pending.Id, approve: true);

        Assert.Equal(10, await s.BalanceAsync());
        await Assert.ThrowsAsync<DomainException>(() => s.Rewards.DecideAsync(HouseEnv.Admin, pending.Id, approve: false));
    }

    [Fact]
    public async Task A_rejected_request_gives_the_points_back()
    {
        var s = new Setup();
        var reward = await s.AddAsync(price: 20);
        await s.GiveAsync(20);
        await s.Rewards.RedeemAsync(HouseEnv.Child, reward.Id);

        var pending = (await s.Rewards.GetAsync(HouseEnv.Admin)).Redemptions.Single();
        await s.Rewards.DecideAsync(HouseEnv.Admin, pending.Id, approve: false);

        Assert.Equal(20, await s.BalanceAsync());
        Assert.Equal(RedemptionStatus.Rejected, (await s.Rewards.GetAsync(HouseEnv.Child)).Redemptions.Single().Status);
    }

    [Fact]
    public async Task A_child_needs_enough_points_and_cannot_ask_twice_while_waiting()
    {
        var s = new Setup();
        var reward = await s.AddAsync(price: 20);
        await s.GiveAsync(19);
        await Assert.ThrowsAsync<DomainException>(() => s.Rewards.RedeemAsync(HouseEnv.Child, reward.Id));

        await s.GiveAsync(41);
        await s.Rewards.RedeemAsync(HouseEnv.Child, reward.Id);
        await Assert.ThrowsAsync<DomainException>(() => s.Rewards.RedeemAsync(HouseEnv.Child, reward.Id));
        Assert.Equal(40, await s.BalanceAsync());
    }

    [Fact]
    public async Task Redeemed_points_cannot_be_removed_as_if_they_were_earned()
    {
        var s = new Setup();
        var reward = await s.AddAsync(price: 5);
        await s.GiveAsync(5);
        await s.Rewards.RedeemAsync(HouseEnv.Child, reward.Id);

        var spent = s.Env.Points.Entries.Single(e => e.Source == PointSource.Redemption);

        await Assert.ThrowsAsync<DomainException>(() => s.Points.RevokeAsync(HouseEnv.Admin, spent.Id));
    }

    [Fact]
    public async Task The_goal_follows_the_reward_and_disappears_when_it_is_paused_or_deleted()
    {
        var s = new Setup();
        var reward = await s.AddAsync(price: 50);
        await s.Rewards.SetGoalAsync(HouseEnv.Child, reward.Id);

        Assert.Equal(reward.Id, (await s.Rewards.GetAsync(HouseEnv.Child)).GoalRewardId);
        Assert.Equal(50, (await s.Points.GetAccountAsync(HouseEnv.Child, null)).Goal!.Price);

        await s.Rewards.UpdateAsync(HouseEnv.Admin, reward.Id, new SaveRewardRequest("x", null, 50, IsActive: false));
        Assert.Null((await s.Rewards.GetAsync(HouseEnv.Child)).GoalRewardId);
        Assert.Empty((await s.Rewards.GetAsync(HouseEnv.Child)).Rewards);
        Assert.Null((await s.Points.GetAccountAsync(HouseEnv.Child, null)).Goal);
        await Assert.ThrowsAsync<NotFoundException>(() => s.Rewards.RedeemAsync(HouseEnv.Child, reward.Id));

        await s.Rewards.DeleteAsync(HouseEnv.Admin, reward.Id);
        Assert.Empty(s.Repo.Goals);
    }

    [Fact]
    public async Task Only_adults_manage_rewards_and_only_children_spend()
    {
        var s = new Setup();
        var reward = await s.AddAsync();

        await Assert.ThrowsAsync<ForbiddenException>(() => s.Rewards.CreateAsync(HouseEnv.Child, new SaveRewardRequest("x", null, 1)));
        await Assert.ThrowsAsync<ForbiddenException>(() => s.Rewards.DeleteAsync(HouseEnv.Child, reward.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => s.Rewards.DecideAsync(HouseEnv.Child, Guid.NewGuid(), true));
        await Assert.ThrowsAsync<ForbiddenException>(() => s.Rewards.RedeemAsync(HouseEnv.Admin, reward.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => s.Rewards.SetGoalAsync(HouseEnv.Admin, reward.Id));
    }

    [Theory]
    [InlineData("", 10)]
    [InlineData("Is", 0)]
    [InlineData("Is", 10_001)]
    public async Task A_reward_needs_a_name_and_a_sensible_price(string name, int price)
    {
        var s = new Setup();

        await Assert.ThrowsAsync<DomainException>(() => s.AddAsync(price, name));
    }
}

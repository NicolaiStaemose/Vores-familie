namespace VoresFamilie.Domain;

/// <summary>Something a child can spend points on. Adults set them up.</summary>
public sealed class Reward
{
    public const int MaxPrice = 10_000;
    public const int MaxNameLength = 100;
    public const string DefaultIcon = "🎁";

    private Reward() { }

    public Guid Id { get; private set; }
    public Guid FamilyId { get; private set; }
    public string Name { get; private set; } = "";
    public string Icon { get; private set; } = DefaultIcon;
    public int Price { get; private set; }
    /// <summary>A paused reward is hidden from the children.</summary>
    public bool IsActive { get; private set; } = true;

    public static Reward Create(Guid familyId, string name, string? icon, int price, bool isActive = true)
    {
        var reward = new Reward { Id = Guid.NewGuid(), FamilyId = familyId };
        reward.Apply(name, icon, price, isActive);
        return reward;
    }

    public void Apply(string name, string? icon, int price, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Belønningen skal have et navn.");
        if (name.Trim().Length > MaxNameLength) throw new DomainException($"Navnet må højst være {MaxNameLength} tegn.");
        if (price < 1 || price > MaxPrice) throw new DomainException($"Prisen skal være mellem 1 og {MaxPrice} point.");
        var chosen = ChecklistIcons.Normalize(icon);
        Name = name.Trim();
        Icon = string.IsNullOrEmpty(chosen) ? DefaultIcon : chosen;
        Price = price;
        IsActive = isActive;
    }
}

public enum RedemptionStatus { Pending, Approved, Rejected }

/// <summary>A child's request for a reward. Name, icon and price are copied, so later changes do not rewrite history.</summary>
public sealed class Redemption
{
    private Redemption() { }

    public Guid Id { get; private set; }
    public Guid FamilyId { get; private set; }
    public Guid MemberId { get; private set; }
    public Guid RewardId { get; private set; }
    public string Name { get; private set; } = "";
    public string Icon { get; private set; } = "";
    public int Price { get; private set; }
    public RedemptionStatus Status { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public Guid? DecidedByMemberId { get; private set; }

    public static Redemption Request(Reward reward, Guid memberId, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), FamilyId = reward.FamilyId, MemberId = memberId, RewardId = reward.Id,
        Name = reward.Name, Icon = reward.Icon, Price = reward.Price, RequestedAt = now,
    };

    public void Decide(bool approve, Guid adultId, DateTimeOffset now)
    {
        if (Status != RedemptionStatus.Pending) throw new DomainException("Anmodningen er allerede behandlet.");
        Status = approve ? RedemptionStatus.Approved : RedemptionStatus.Rejected;
        DecidedByMemberId = adultId;
        DecidedAt = now;
    }
}

/// <summary>The one reward a child is saving up for.</summary>
public sealed class SavingGoal
{
    private SavingGoal() { }

    public Guid MemberId { get; private set; }
    public Guid FamilyId { get; private set; }
    public Guid RewardId { get; private set; }

    public static SavingGoal Create(Guid familyId, Guid memberId, Guid rewardId) =>
        new() { FamilyId = familyId, MemberId = memberId, RewardId = rewardId };

    public void ChangeTo(Guid rewardId) => RewardId = rewardId;
}

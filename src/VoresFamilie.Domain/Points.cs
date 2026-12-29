namespace VoresFamilie.Domain;

public enum PointSource { Routine, HouseholdTask, Cleaning, Praise, Redemption, Streak }

/// <summary>
/// One line in a child's point log; the balance is the sum of the lines that have not been revoked.
/// <see cref="SourceKey"/> identifies what was rewarded, so the same thing is never rewarded twice.
/// </summary>
public sealed class PointEntry
{
    public const int MaxNoteLength = 200;

    private PointEntry() { }

    public Guid Id { get; private set; }
    public Guid FamilyId { get; private set; }
    public Guid MemberId { get; private set; }
    public int Amount { get; private set; }
    public DateOnly Date { get; private set; }
    public PointSource Source { get; private set; }
    public string SourceKey { get; private set; } = "";
    public string Note { get; private set; } = "";
    public Guid CreatedByMemberId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    /// <summary>Set when an adult takes the points back. The line is kept, so the same thing cannot be earned again.</summary>
    public bool IsRevoked { get; private set; }

    public static PointEntry Create(Guid familyId, Guid memberId, int amount, DateOnly date, PointSource source,
        string sourceKey, string note, Guid createdBy, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), FamilyId = familyId, MemberId = memberId, Amount = amount, Date = date, Source = source,
        SourceKey = sourceKey, Note = note.Length > MaxNoteLength ? note[..MaxNoteLength] : note,
        CreatedByMemberId = createdBy, CreatedAt = now,
    };

    public void Revoke() => IsRevoked = true;
}

/// <summary>Point values, and who earns, sees and manages points. Only children earn points.</summary>
public static class PointRules
{
    public const int Routine = 5;
    public const int HouseholdTask = 2;
    public const int Cleaning = 10;
    public const int Max = 100;

    public static bool CanEarn(FamilyMember member) => member.Role == Role.Barn;

    /// <summary>Adults give praise and take points back.</summary>
    public static bool CanManage(FamilyMember actor) => actor.Role is Role.Admin or Role.Voksen;

    public static bool CanView(FamilyMember actor, Guid memberId) => actor.Id == memberId || CanManage(actor);

    /// <summary>A task's own point value: null means the default, 0 means the task gives no points.</summary>
    public static int? Validate(int? points) =>
        points is < 0 or > Max ? throw new DomainException($"Point skal være mellem 0 og {Max}.") : points;
}

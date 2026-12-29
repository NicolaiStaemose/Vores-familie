namespace VoresFamilie.Domain;

/// <summary>A day on which a child finished every routine that was due.</summary>
public sealed class StreakDay
{
    private StreakDay() { }

    public Guid MemberId { get; private set; }
    public DateOnly Date { get; private set; }
    public Guid FamilyId { get; private set; }

    public static StreakDay Create(Guid familyId, Guid memberId, DateOnly date) =>
        new() { FamilyId = familyId, MemberId = memberId, Date = date };
}

public sealed record Streak(int Days, bool FreeDayUsed, IReadOnlyList<DateOnly> BonusDates)
{
    public int DaysToBonus => StreakRules.BonusEvery - Days % StreakRules.BonusEvery;
}

/// <summary>
/// Days in a row with all routines done. Days without routines are skipped. One missed day does not break the row,
/// two missed days within seven days do. Today and yesterday can still be ticked, so they are not missed yet.
/// </summary>
public static class StreakRules
{
    public const int BonusEvery = 7;
    public const int Bonus = 20;
    public const int FreeDayWindow = 7;

    public static Streak Calculate(IReadOnlySet<DateOnly> completed, Func<DateOnly, bool> hasRoutines, DateOnly today)
    {
        var days = 0;
        DateOnly? lastMiss = null;
        var bonuses = new List<DateOnly>();
        for (var date = completed.Count > 0 ? completed.Min() : today; date <= today; date = date.AddDays(1))
        {
            if (completed.Contains(date))
            {
                if (++days % BonusEvery == 0) bonuses.Add(date);
            }
            else if (date < today.AddDays(-1) && hasRoutines(date))
            {
                if (lastMiss is { } miss && date.DayNumber - miss.DayNumber < FreeDayWindow) (days, lastMiss) = (0, null);
                else if (days > 0) lastMiss = date;
            }
        }
        var used = lastMiss is { } last && today.DayNumber - last.DayNumber < FreeDayWindow;
        return new Streak(days, used, bonuses);
    }
}

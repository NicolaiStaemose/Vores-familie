using VoresFamilie.Application;
using VoresFamilie.Domain;

namespace VoresFamilie.Application.Tests;

public class StreakRuleTests
{
    private static readonly DateOnly Today = new(2026, 10, 30);

    /// <summary>One character per day, ending today: x = done, - = not done.</summary>
    private static Streak Calculate(string pattern, Func<DateOnly, bool>? hasRoutines = null)
    {
        var done = pattern.Select((c, i) => (c, date: Today.AddDays(i - pattern.Length + 1)))
            .Where(d => d.c == 'x').Select(d => d.date).ToHashSet();
        return StreakRules.Calculate(done, hasRoutines ?? (_ => true), Today);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("xxx", 3)]
    [InlineData("xxx--", 3)]        // yesterday and today can still be ticked
    [InlineData("xxx-xx", 5)]       // one free day
    [InlineData("xx-xx-xx", 2)]     // two misses within a week break the row
    [InlineData("xx-xxxxxx-xx", 10)] // misses a week apart are both free
    [InlineData("xx----xx", 2)]
    public void Counts_the_row(string pattern, int days) => Assert.Equal(days, Calculate(pattern).Days);

    [Fact]
    public void Every_seventh_counted_day_earns_a_bonus()
    {
        var streak = Calculate("xxxxxxx-xxxxxxx");

        Assert.Equal([Today.AddDays(-8), Today], streak.BonusDates);
        Assert.Equal(7, streak.DaysToBonus);
    }

    [Fact]
    public void Days_without_routines_are_skipped()
    {
        var streak = Calculate("xx--xx", d => d != Today.AddDays(-3) && d != Today.AddDays(-2));

        Assert.Equal((4, false), (streak.Days, streak.FreeDayUsed));
    }
}

public class StreakPointTests
{
    private static readonly DateOnly Monday = DailyEnv.Monday;

    private static async Task<(DailyEnv, ChecklistItemDto, ChecklistItemDto)> NewAsync()
    {
        var env = new DailyEnv();
        env.GoToDay(Monday);
        var morning = await env.AddRoutine(DailyEnv.Admin, env.ChildId, RoutineSlot.Morning, "Børst tænder");
        var evening = await env.AddRoutine(DailyEnv.Admin, env.ChildId, RoutineSlot.Evening, "Pak taske");
        return (env, morning, evening);
    }

    private static int Bonuses(DailyEnv env) => env.Points.Entries.Count(e => e.Source == PointSource.Streak);

    [Fact]
    public async Task A_day_counts_only_when_both_routines_are_done()
    {
        var (env, morning, evening) = await NewAsync();

        await env.Service.SetDoneAsync(DailyEnv.Child, morning.Id, Monday, true);
        Assert.Empty(env.Points.Days);

        await env.Service.SetDoneAsync(DailyEnv.Child, evening.Id, Monday, true);
        Assert.Single(env.Points.Days);

        await env.Service.SetDoneAsync(DailyEnv.Child, morning.Id, Monday, false);
        Assert.Empty(env.Points.Days);
    }

    [Fact]
    public async Task The_seventh_day_gives_a_bonus_once_and_unticking_takes_it_back()
    {
        var (env, morning, evening) = await NewAsync();
        for (var i = 0; i < 7; i++)
        {
            env.GoToDay(Monday.AddDays(i));
            await env.Service.SetDoneAsync(DailyEnv.Child, morning.Id, Monday.AddDays(i), true);
            await env.Service.SetDoneAsync(DailyEnv.Child, evening.Id, Monday.AddDays(i), true);
        }
        Assert.Equal(1, Bonuses(env));

        var seventh = Monday.AddDays(6);
        await env.Service.SetDoneAsync(DailyEnv.Child, evening.Id, seventh, false);
        Assert.Equal(0, Bonuses(env));

        await env.Service.SetDoneAsync(DailyEnv.Child, evening.Id, seventh, true);
        Assert.Equal(1, Bonuses(env));
    }
}

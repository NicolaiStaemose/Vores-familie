using VoresFamilie.Application;
using VoresFamilie.Domain;

namespace VoresFamilie.Application.Tests;

public class ChecklistPointTests
{
    private static readonly DateOnly Monday = DailyEnv.Monday;

    private static int Balance(MemPoints points, Guid member) => points.Entries.Where(e => e.MemberId == member && !e.IsRevoked).Sum(e => e.Amount);

    private static DailyEnv New()
    {
        var env = new DailyEnv();
        env.GoToDay(Monday);
        return env;
    }

    [Fact]
    public async Task A_routine_gives_points_only_when_all_of_it_is_ticked_and_takes_them_back_on_untick()
    {
        var env = New();
        var teeth = await env.AddRoutine(DailyEnv.Admin, env.ChildId, RoutineSlot.Morning, "Børst tænder");
        var dress = await env.AddRoutine(DailyEnv.Admin, env.ChildId, RoutineSlot.Morning, "Tag tøj på");
        await env.AddRoutine(DailyEnv.Admin, env.ChildId, RoutineSlot.Evening, "Pak taske");
        await env.AddRoutine(DailyEnv.Admin, env.ChildId, RoutineSlot.Morning, "Kun lørdag", DaysOfWeek.Saturday);

        await env.Service.SetDoneAsync(DailyEnv.Child, teeth.Id, Monday, true);
        Assert.Equal(0, Balance(env.Points, env.ChildId));

        await env.Service.SetDoneAsync(DailyEnv.Child, dress.Id, Monday, true);
        await env.Service.SetDoneAsync(DailyEnv.Child, dress.Id, Monday, true);
        Assert.Equal(PointRules.Routine, Balance(env.Points, env.ChildId));
        Assert.Equal("Morgenrutine", env.Points.Entries.Single().Note);

        await env.Service.SetDoneAsync(DailyEnv.Child, teeth.Id, Monday, false);
        Assert.Empty(env.Points.Entries);
    }

    [Fact]
    public async Task A_task_goes_to_the_responsible_child_even_when_an_adult_ticks_it()
    {
        var env = New();
        var task = await env.AddTask(DailyEnv.Admin, "Smøre madpakker", env.ChildId);

        await env.Service.SetDoneAsync(DailyEnv.Admin, task.Id, Monday, true);

        Assert.Equal(PointRules.HouseholdTask, Balance(env.Points, env.ChildId));
    }

    [Fact]
    public async Task A_task_for_everyone_goes_to_the_child_who_ticks_it_and_adults_earn_nothing()
    {
        var env = New();
        var task = await env.AddTask(DailyEnv.Admin, "Rydde køkken", null);

        await env.Service.SetDoneAsync(DailyEnv.Sibling, task.Id, Monday, true);
        Assert.Equal(PointRules.HouseholdTask, Balance(env.Points, env.SiblingId));

        await env.Service.SetDoneAsync(DailyEnv.Sibling, task.Id, Monday, false);
        await env.Service.SetDoneAsync(DailyEnv.Admin, task.Id, Monday, true);
        Assert.Empty(env.Points.Entries);
    }

    [Fact]
    public async Task Points_taken_back_by_an_adult_cannot_be_earned_again_by_ticking_again()
    {
        var env = New();
        var task = await env.AddTask(DailyEnv.Admin, "Smøre madpakker", env.ChildId);
        await env.Service.SetDoneAsync(DailyEnv.Child, task.Id, Monday, true);
        env.Points.Entries.Single().Revoke();

        await env.Service.SetDoneAsync(DailyEnv.Child, task.Id, Monday, false);
        await env.Service.SetDoneAsync(DailyEnv.Child, task.Id, Monday, true);

        Assert.Single(env.Points.Entries);
        Assert.Equal(0, Balance(env.Points, env.ChildId));
    }
}

public class CleaningPointTests
{
    private static readonly DateOnly Monday = HouseEnv.Monday;

    private static async Task<(HouseEnv, CleaningDto)> NewAsync(int interval = 7, int? points = null, bool forChild = true)
    {
        var env = new HouseEnv();
        env.GoToDay(Monday);
        var task = await env.Cleaning.CreateAsync(HouseEnv.Admin,
            new SaveCleaningRequest("Støvsug", "Stue", interval, forChild ? env.ChildId : null, points));
        return (env, task);
    }

    private static int Sum(HouseEnv env) => env.Points.Entries.Sum(e => e.Amount);

    [Fact]
    public async Task Cleaning_gives_points_only_when_it_was_due()
    {
        var (env, task) = await NewAsync(points: 15);

        await env.Cleaning.MarkDoneAsync(HouseEnv.Child, task.Id, null);
        env.GoToDay(Monday.AddDays(1));
        await env.Cleaning.MarkDoneAsync(HouseEnv.Child, task.Id, null);
        Assert.Equal(15, Sum(env));

        env.GoToDay(Monday.AddDays(8));
        await env.Cleaning.MarkDoneAsync(HouseEnv.Child, task.Id, null);
        Assert.Equal(30, Sum(env));
    }

    [Fact]
    public async Task Old_dates_give_no_points()
    {
        var (env, task) = await NewAsync(interval: 1);

        for (var back = 10; back >= 0; back--)
            await env.Cleaning.MarkDoneAsync(HouseEnv.Child, task.Id, new MarkCleaningDoneRequest(Monday.AddDays(-back)));

        Assert.Equal(2 * PointRules.Cleaning, Sum(env)); // yesterday and today
    }

    [Fact]
    public async Task Undo_restores_the_previous_date_and_takes_the_points_back()
    {
        var (env, task) = await NewAsync();
        await env.Cleaning.MarkDoneAsync(HouseEnv.Child, task.Id, null);
        await env.Cleaning.MarkDoneAsync(HouseEnv.Child, task.Id, null); // double tap keeps the undo step

        var undone = await env.Cleaning.UndoDoneAsync(HouseEnv.Child, task.Id);

        Assert.Null(undone.LastDoneOn);
        Assert.False(undone.CanUndo);
        Assert.Empty(env.Points.Entries);
        await Assert.ThrowsAsync<DomainException>(() => env.Cleaning.UndoDoneAsync(HouseEnv.Child, task.Id));
    }

    [Fact]
    public async Task A_child_cannot_undo_what_someone_else_marked()
    {
        var (env, task) = await NewAsync(forChild: false);
        await env.Cleaning.MarkDoneAsync(HouseEnv.Admin, task.Id, null);

        await Assert.ThrowsAsync<ForbiddenException>(() => env.Cleaning.UndoDoneAsync(HouseEnv.Child, task.Id));
        Assert.Empty(env.Points.Entries); // nobody in particular, marked by an adult
    }
}

public class PointServiceTests
{
    private static (HouseEnv, PointService) New()
    {
        var env = new HouseEnv();
        return (env, new PointService(env.Base.Families, env.Points, new MemRewards(), new MemChecklist(), env.Base.Time));
    }

    [Fact]
    public async Task Adults_give_praise_and_take_it_back()
    {
        var (env, service) = New();

        var account = await service.GivePraiseAsync(HouseEnv.Admin, new GivePraiseRequest(env.ChildId, 7, "Tak for hjælpen"));
        Assert.Equal((7, "Emma"), (account.Balance, account.MemberName));

        await service.RevokeAsync(HouseEnv.Admin, account.History.Single().Id);

        var after = await service.GetAccountAsync(HouseEnv.Child, null);
        Assert.Equal(0, after.Balance);
        Assert.True(after.History.Single().IsRevoked);
    }

    [Fact]
    public async Task Children_see_only_their_own_points_and_cannot_manage_any()
    {
        var (env, service) = New();

        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetAccountAsync(HouseEnv.Child, env.SiblingId));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GivePraiseAsync(HouseEnv.Child, new GivePraiseRequest(env.ChildId, 5, "Mig selv")));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.RevokeAsync(HouseEnv.Child, Guid.NewGuid()));
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetAccountAsync(HouseEnv.Admin, null)); // adults have none
    }

    [Theory]
    [InlineData(0, "x")]
    [InlineData(101, "x")]
    [InlineData(5, " ")]
    public async Task Praise_needs_a_sensible_amount_and_a_reason(int points, string note)
    {
        var (env, service) = New();

        await Assert.ThrowsAsync<DomainException>(() =>
            service.GivePraiseAsync(HouseEnv.Admin, new GivePraiseRequest(env.ChildId, points, note)));
    }
}

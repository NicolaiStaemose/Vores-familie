using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VoresFamilie.Infrastructure;

namespace VoresFamilie.Api.Tests;

public class SqliteUpgradeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Missing_tables_are_added_to_an_existing_sqlite_file()
    {
        _ = factory.CreateClient(); // starts the app, which creates the full schema
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            // Simulate a database from an earlier phase that has no calendar tables.
            await db.Database.ExecuteSqlRawAsync("DROP TABLE CalendarEvents");
            await db.Database.ExecuteSqlRawAsync("DROP TABLE HomeworkCompletions");
            Assert.False(await HasTable(db, "CalendarEvents"));
        }

        await factory.Services.InitializeDatabaseAsync();

        using var after = factory.Services.CreateScope();
        var db2 = after.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await HasTable(db2, "CalendarEvents"));
        Assert.True(await HasTable(db2, "HomeworkCompletions"));
        Assert.Empty(await db2.CalendarEvents.ToListAsync()); // the restored table is usable
    }

    [Fact]
    public async Task Missing_columns_are_added_to_an_existing_table()
    {
        _ = factory.CreateClient();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            // Simulate a database from before the Icon column existed.
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE ChecklistItems DROP COLUMN Icon");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE ShoppingItems DROP COLUMN Price");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE ShoppingItems DROP COLUMN Store");
            Assert.False(await HasColumn(db, "ChecklistItems", "Icon"));
        }

        await factory.Services.InitializeDatabaseAsync();

        using var after = factory.Services.CreateScope();
        var db2 = after.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await HasColumn(db2, "ChecklistItems", "Icon"));
        Assert.True(await HasColumn(db2, "ShoppingItems", "Price"));
        Assert.Empty(await db2.ShoppingItems.ToListAsync());
        Assert.Empty(await db2.ChecklistItems.ToListAsync()); // the table is usable with the restored column
    }

    [Fact]
    public async Task The_point_log_and_columns_are_added_to_a_database_from_before_points()
    {
        _ = factory.CreateClient();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync("DROP TABLE PointEntries");
            foreach (var table in new[] { "Rewards", "Redemptions", "SavingGoals", "StreakDays" })
#pragma warning disable EF1002 // table names are constants from this test
                await db.Database.ExecuteSqlRawAsync($"DROP TABLE {table}");
#pragma warning restore EF1002
#pragma warning disable EF1002 // column names are constants from this test
            foreach (var column in new[] { "Points", "CanUndo", "PreviousDoneOn", "PreviousDoneByMemberId" })
                await db.Database.ExecuteSqlRawAsync($"ALTER TABLE CleaningTasks DROP COLUMN {column}");
#pragma warning restore EF1002
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE ChecklistItems DROP COLUMN Points");
        }

        await factory.Services.InitializeDatabaseAsync();

        using var after = factory.Services.CreateScope();
        var db2 = after.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await db2.PointEntries.ToListAsync());
        Assert.Empty(await db2.Rewards.ToListAsync());
        Assert.Empty(await db2.Redemptions.ToListAsync());
        Assert.Empty(await db2.SavingGoals.ToListAsync());
        Assert.Empty(await db2.StreakDays.ToListAsync());
        Assert.Empty(await db2.CleaningTasks.ToListAsync());
        Assert.Empty(await db2.ChecklistItems.ToListAsync());
    }

    private static async Task<bool> HasColumn(AppDbContext db, string table, string column) =>
        await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM pragma_table_info({table}) WHERE name = {column}").SingleAsync() > 0;

    private static async Task<bool> HasTable(AppDbContext db, string name) =>
        await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM sqlite_master WHERE name = {name}").SingleAsync() > 0;
}


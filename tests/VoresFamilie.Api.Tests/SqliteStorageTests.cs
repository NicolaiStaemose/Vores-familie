using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using VoresFamilie.Application;
using VoresFamilie.Infrastructure;

namespace VoresFamilie.Api.Tests;

public sealed class SqliteStorageTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("vf-data-").FullName;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_folder, recursive: true); } catch { /* best effort */ }
    }

    [Fact]
    public async Task With_a_data_path_the_database_keys_and_backup_are_kept_there()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("Storage:DataPath", _folder);
            b.UseSetting("Google:Mode", "Fake");
        });
        var client = factory.CreateClient();
        var response = await client.PostAsync("/api/auth/register", new { email = "a@test.dk", password = "hemmelig123" });
        response.EnsureSuccessStatusCode(); // signing in creates an encryption key

        var database = Path.Combine(_folder, "vores-familie.db");
        Assert.True(File.Exists(database));
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(_folder, "keys"), "*.xml"));
        Assert.Equal("delete", Scalar(database, "PRAGMA journal_mode"));

        var backups = Path.Combine(_folder, "backups");
        for (var i = 0; i < 100 && !(Directory.Exists(backups) && Directory.GetFiles(backups, "*.db").Length > 0); i++)
            await Task.Delay(100);
        Assert.Single(Directory.GetFiles(backups, "*.db"));
    }

    [Fact]
    public async Task One_backup_per_day_and_only_the_newest_seven_are_kept()
    {
        var database = Path.Combine(_folder, "source.db");
        Scalar(database, "CREATE TABLE T (Name TEXT); INSERT INTO T VALUES ('mælk')");
        var clock = new MovableClock { UtcNow = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero) };
        var backups = Path.Combine(_folder, "backups");
        var backup = new SqliteBackup($"Data Source={database}", backups, clock);

        Assert.NotNull(await backup.RunAsync());
        Assert.Null(await backup.RunAsync()); // same day

        for (var day = 0; day < 9; day++)
        {
            clock.UtcNow = clock.UtcNow.AddDays(1);
            await backup.RunAsync();
        }

        var files = Directory.GetFiles(backups).Select(Path.GetFileName).Order().ToList();
        Assert.Equal(SqliteBackup.Keep, files.Count);
        Assert.Equal("vores-familie-2026-12-04.db", files[0]);
        Assert.Equal("vores-familie-2026-12-10.db", files[^1]);
        Assert.Equal("mælk", Scalar(Path.Combine(backups, files[^1]!), "SELECT Name FROM T"));
    }

    private static string? Scalar(string database, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={database};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar()?.ToString();
    }

    private sealed class MovableClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; }
    }
}

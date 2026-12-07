using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VoresFamilie.Application;

namespace VoresFamilie.Infrastructure;

/// <summary>One copy of the database per day; the newest <see cref="Keep"/> are kept.</summary>
public sealed class SqliteBackup(string connectionString, string folder, IClock clock)
{
    public const int Keep = 7;

    /// <summary>Returns the new file, or null when today's copy is already there.</summary>
    public async Task<string?> RunAsync(CancellationToken ct = default)
    {
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"vores-familie-{clock.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.db");
        if (File.Exists(file)) return null;

        // Written under another name first, so a half-finished copy never looks like a backup.
        var temp = file + ".tmp";
        File.Delete(temp);
        await using (var source = new SqliteConnection(connectionString))
        await using (var target = new SqliteConnection($"Data Source={temp};Pooling=False"))
        {
            await source.OpenAsync(ct);
            await target.OpenAsync(ct);
            source.BackupDatabase(target); // consistent even while the app is writing
        }
        File.Move(temp, file, overwrite: true);

        foreach (var old in Directory.GetFiles(folder, "vores-familie-*.db").OrderDescending().Skip(Keep))
            File.Delete(old);
        return file;
    }
}

/// <summary>Checks every hour while the app is awake, and right after it starts.</summary>
public sealed class SqliteBackupHostedService(SqliteBackup backup, ILogger<SqliteBackupHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        try
        {
            do
            {
                try
                {
                    var file = await backup.RunAsync(stoppingToken);
                    if (file is not null) logger.LogInformation("Database backup written: {File}", file);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Database backup failed");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { /* shutting down */ }
    }
}

using Microsoft.Extensions.Configuration;

namespace VoresFamilie.Infrastructure;

/// <summary>
/// Storage:DataPath is one folder that holds everything that must survive a new release: the SQLite file, the
/// encryption keys and the backups. A relative path is placed under HOME, which on Azure App Service is the disk
/// that releases do not touch.
/// </summary>
public static class DataFolder
{
    public const string DatabaseFile = "vores-familie.db";

    public static string? From(IConfiguration config)
    {
        var path = config["Storage:DataPath"];
        if (string.IsNullOrWhiteSpace(path)) return null;
        var home = Environment.GetEnvironmentVariable("HOME") ?? Directory.GetCurrentDirectory();
        return Directory.CreateDirectory(Path.Combine(home, path)).FullName;
    }
}

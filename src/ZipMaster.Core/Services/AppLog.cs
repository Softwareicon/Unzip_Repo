using System.Text;

namespace ZipMaster.Core.Services;

/// <summary>Minimal thread-safe file logger (one file per day, kept for 14 days).</summary>
public static class AppLog
{
    private static readonly object Gate = new();

    /// <summary>Folder for log files. Logging is disabled while this is null.</summary>
    public static string? Directory { get; set; }

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(Exception ex, string context) =>
        Write("ERROR", $"{context}: {ex.GetType().FullName}: {ex.Message}{Environment.NewLine}{ex}");

    public static string? CurrentLogFile =>
        Directory is null ? null : Path.Combine(Directory, $"zipmaster-{DateTime.Now:yyyyMMdd}.log");

    private static void Write(string level, string message)
    {
        var file = CurrentLogFile;
        if (file is null)
        {
            return;
        }

        try
        {
            lock (Gate)
            {
                System.IO.Directory.CreateDirectory(Directory!);
                File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}", Encoding.UTF8);
            }
        }
        catch (Exception)
        {
            // Logging must never break the application.
        }
    }

    public static void CleanupOldLogs(int keepDays = 14)
    {
        if (Directory is null || !System.IO.Directory.Exists(Directory))
        {
            return;
        }

        try
        {
            foreach (var file in System.IO.Directory.EnumerateFiles(Directory, "zipmaster-*.log"))
            {
                if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-keepDays))
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception)
        {
            // Ignore cleanup problems.
        }
    }
}

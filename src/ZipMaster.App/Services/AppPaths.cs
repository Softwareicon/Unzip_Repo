using System.IO;

namespace ZipMaster.App.Services;

/// <summary>Well-known folders used by ZIPMASTER.</summary>
public static class AppPaths
{
    /// <summary>%AppData%\ZIPMASTER — settings and history.</summary>
    public static string DataFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZIPMASTER");

    /// <summary>%LocalAppData%\ZIPMASTER\Logs — diagnostic logs.</summary>
    public static string LogsFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZIPMASTER", "Logs");

    public static string ExecutablePath => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "ZIPMASTER.exe");

    public static string InstallFolder => AppContext.BaseDirectory;

    public static string UserManualPath => Path.Combine(AppContext.BaseDirectory, "Docs", "ZIPMASTER User Manual.html");

    public static string ArchiveIconPath => Path.Combine(AppContext.BaseDirectory, "ZIPMASTER-Archive.ico");

    public static string DocumentsFolder => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
}

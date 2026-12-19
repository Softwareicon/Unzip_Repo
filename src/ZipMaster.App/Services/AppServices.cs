using ZipMaster.Core.Persistence;
using ZipMaster.Core.Services;

namespace ZipMaster.App.Services;

/// <summary>Composition root: the single instances of every service, created at startup.</summary>
public static class AppServices
{
    private static SettingsService? _settings;
    private static HistoryService? _history;

    public static SettingsService Settings => _settings ?? throw new InvalidOperationException("Services are not initialized.");
    public static HistoryService History => _history ?? throw new InvalidOperationException("Services are not initialized.");
    public static ArchiveService Archives { get; } = new();
    public static IDialogService Dialogs { get; } = new DialogService();
    public static ThemeService Theme { get; } = new();
    public static OperationRunner Runner { get; } = new();
    public static ShellIntegrationService Shell { get; } = new();
    public static ArchiveWorkflows Workflows { get; } = new();

    public static void Initialize()
    {
        AppLog.Directory = AppPaths.LogsFolder;
        AppLog.CleanupOldLogs();
        _settings = new SettingsService(AppPaths.DataFolder);
        _history = new HistoryService(AppPaths.DataFolder, () => _settings.Current.RememberRecentArchives);
    }
}

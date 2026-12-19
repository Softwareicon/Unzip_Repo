using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZipMaster.App.Services;
using ZipMaster.App.Views.Dialogs;
using ZipMaster.Core.Models;
using ZipMaster.Core.Persistence;
using ZipMaster.Core.Services;

namespace ZipMaster.App.ViewModels;

/// <summary>Settings page. Every change is saved immediately.</summary>
public sealed partial class SettingsViewModel : ObservableObject, IPageViewModel
{
    private bool _loading;

    public SettingsViewModel()
    {
        Load();
    }

    public IReadOnlyList<Option<CompressionLevelOption>> LevelOptions => Options.Levels;
    public IReadOnlyList<Option<OverwriteMode>> OverwriteOptions => Options.Overwrite;
    public IReadOnlyList<Option<AppTheme>> ThemeOptions => Options.Themes;
    public IReadOnlyList<Option<ZipEncryptionMethod>> EncryptionOptions => Options.Encryption;
    public IReadOnlyList<Option<ArchiveFormat>> FormatOptions => Options.CreateFormats;

    [ObservableProperty] private string _defaultExtractLocation = string.Empty;
    [ObservableProperty] private string _defaultArchiveLocation = string.Empty;
    [ObservableProperty] private CompressionLevelOption _defaultCompressionLevel;
    [ObservableProperty] private ArchiveFormat _defaultArchiveFormat;
    [ObservableProperty] private ZipEncryptionMethod _defaultEncryption;
    [ObservableProperty] private OverwriteMode _defaultOverwriteMode;
    [ObservableProperty] private AppTheme _theme;
    [ObservableProperty] private bool _confirmBeforeOverwriting;
    [ObservableProperty] private bool _openDestinationAfterExtraction;
    [ObservableProperty] private bool _rememberRecentArchives;
    [ObservableProperty] private bool _showSplashScreen;
    [ObservableProperty] private bool _preserveFolderStructure;

    [ObservableProperty] private string _shellStatus = string.Empty;
    [ObservableProperty] private bool _isShellRegisteredForUser;
    [ObservableProperty] private bool _associateOnRegister = true;
    [ObservableProperty] private string _savedMessage = "Changes are saved automatically.";

    public string SettingsFile => AppServices.Settings.FilePath;
    public string LogsFolder => AppPaths.LogsFolder;

    public void OnNavigatedTo()
    {
        Load();
    }

    private void Load()
    {
        _loading = true;
        var s = AppServices.Settings.Current;
        DefaultExtractLocation = s.DefaultExtractLocation;
        DefaultArchiveLocation = s.DefaultArchiveLocation;
        DefaultCompressionLevel = s.DefaultCompressionLevel;
        DefaultArchiveFormat = s.DefaultArchiveFormat;
        DefaultEncryption = s.DefaultEncryption;
        DefaultOverwriteMode = s.DefaultOverwriteMode;
        Theme = s.Theme;
        ConfirmBeforeOverwriting = s.ConfirmBeforeOverwriting;
        OpenDestinationAfterExtraction = s.OpenDestinationAfterExtraction;
        RememberRecentArchives = s.RememberRecentArchives;
        ShowSplashScreen = s.ShowSplashScreen;
        PreserveFolderStructure = s.PreserveFolderStructure;
        _loading = false;
        RefreshShellStatus();
    }

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_loading || e.PropertyName is nameof(ShellStatus) or nameof(IsShellRegisteredForUser) or nameof(AssociateOnRegister)
                or nameof(SavedMessage))
        {
            return;
        }

        Save();
        if (e.PropertyName == nameof(Theme))
        {
            AppServices.Theme.Apply(Theme);
        }
    }

    private void Save()
    {
        AppServices.Settings.Update(s =>
        {
            s.DefaultExtractLocation = DefaultExtractLocation.Trim();
            s.DefaultArchiveLocation = DefaultArchiveLocation.Trim();
            s.DefaultCompressionLevel = DefaultCompressionLevel;
            s.DefaultArchiveFormat = DefaultArchiveFormat;
            s.DefaultEncryption = DefaultEncryption;
            s.DefaultOverwriteMode = DefaultOverwriteMode;
            s.Theme = Theme;
            s.ConfirmBeforeOverwriting = ConfirmBeforeOverwriting;
            s.OpenDestinationAfterExtraction = OpenDestinationAfterExtraction;
            s.RememberRecentArchives = RememberRecentArchives;
            s.ShowSplashScreen = ShowSplashScreen;
            s.PreserveFolderStructure = PreserveFolderStructure;
        });
        SavedMessage = "All changes are saved automatically.";
    }

    private void RefreshShellStatus()
    {
        var scope = AppServices.Shell.GetContextMenuScope();
        IsShellRegisteredForUser = scope == ShellIntegrationScope.CurrentUser;
        ShellStatus = scope switch
        {
            ShellIntegrationScope.AllUsers => "Installed for all users by ZIPMASTER Setup. Right-click any file or folder and choose ZIPMASTER. On Windows 11, the commands are under \"Show more options\".",
            ShellIntegrationScope.CurrentUser => "Enabled for your user account. Right-click any file or folder and choose ZIPMASTER. On Windows 11, the commands are under \"Show more options\".",
            _ => "Not enabled. Turn it on to add ZIPMASTER commands to the File Explorer right-click menu.",
        };
    }

    [RelayCommand]
    private void BrowseExtractLocation()
    {
        var folder = AppServices.Dialogs.PickFolder("Default extraction folder", DefaultExtractLocation);
        if (folder is not null)
        {
            DefaultExtractLocation = folder;
        }
    }

    [RelayCommand]
    private void ResetExtractLocation() => DefaultExtractLocation = string.Empty;

    [RelayCommand]
    private void BrowseArchiveLocation()
    {
        var folder = AppServices.Dialogs.PickFolder("Default folder for new archives", DefaultArchiveLocation);
        if (folder is not null)
        {
            DefaultArchiveLocation = folder;
        }
    }

    [RelayCommand]
    private void ResetArchiveLocation() => DefaultArchiveLocation = string.Empty;

    [RelayCommand]
    private void ClearHistory()
    {
        if (AppServices.Dialogs.Confirm("Clear application history?",
                "Recent archives, recently extracted files, the compression history and statistics will be removed. Your files are not affected.",
                "Clear history", destructive: true))
        {
            AppServices.History.ClearHistory(includeStatistics: true);
            AppServices.Dialogs.ShowMessage("History cleared", "The application history was cleared.", MessageKind.Success);
        }
    }

    [RelayCommand]
    private void RegisterShell()
    {
        if (AssociateOnRegister && !AppServices.Dialogs.Confirm("Open archives with ZIPMASTER?",
                "ZIPMASTER will be set as the program that opens .zip, .rar, .7z, .tar, .gz, .bz2 and .xz files for your account. " +
                "If Windows keeps using another program, choose ZIPMASTER in Settings → Apps → Default apps.",
                "Allow"))
        {
            AssociateOnRegister = false;
        }

        try
        {
            AppServices.Shell.Register(AssociateOnRegister);
            RefreshShellStatus();
            AppServices.Dialogs.ShowMessage("Explorer integration enabled",
                "Right-click a file or folder in File Explorer and choose ZIPMASTER. On Windows 11, select \"Show more options\" first.",
                MessageKind.Success);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "Register shell integration");
            AppServices.Dialogs.ShowError(ex, "Explorer integration could not be enabled");
        }
    }

    [RelayCommand]
    private void UnregisterShell()
    {
        try
        {
            AppServices.Shell.Unregister();
            RefreshShellStatus();
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "Unregister shell integration");
            AppServices.Dialogs.ShowError(ex, "Explorer integration could not be removed");
        }
    }

    [RelayCommand]
    private void OpenDefaultApps() => ShellLauncher.OpenDefaultAppsSettings();

    [RelayCommand]
    private void OpenLogs()
    {
        Directory.CreateDirectory(AppPaths.LogsFolder);
        ShellLauncher.OpenFolder(AppPaths.LogsFolder);
    }

    [RelayCommand]
    private void ResetDefaults()
    {
        if (AppServices.Dialogs.Confirm("Restore default settings?", "All settings will return to their original values.", "Restore defaults"))
        {
            AppServices.Settings.ResetToDefaults();
            Load();
            AppServices.Theme.Apply(AppServices.Settings.Current.Theme);
        }
    }
}

using System.Collections.ObjectModel;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZipMaster.App.Services;
using ZipMaster.Core.Models;

namespace ZipMaster.App.ViewModels;

/// <summary>Shell of the application: navigation sidebar and the current page.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly Dictionary<PageKind, object> _pages = new();

    public MainViewModel()
    {
        NavItems = new ObservableCollection<NavItem>
        {
            new(PageKind.Home, "Home", "\uE80F"),
            new(PageKind.Create, "Create Archive", "\uE710"),
            new(PageKind.Compress, "Compress Files", "\uE7B8"),
            new(PageKind.Extract, "Extract Archive", "\uE896"),
            new(PageKind.Browser, "Open Archive", "\uE838"),
            new(PageKind.Recent, "Recent Files", "\uE823"),
            new(PageKind.History, "Compression History", "\uE81C"),
            new(PageKind.Settings, "Settings", "\uE713", StartsGroup: true),
            new(PageKind.Help, "Help", "\uE897"),
            new(PageKind.About, "About ZIPMASTER", "\uE946"),
        };

        AppServices.Theme.ThemeChanged += (_, _) => OnPropertyChanged(nameof(ThemeGlyph));
        SelectedNavItem = NavItems[0];
    }

    public ObservableCollection<NavItem> NavItems { get; }

    [ObservableProperty] private NavItem? _selectedNavItem;
    [ObservableProperty] private object? _currentPage;

    public string VersionText { get; } = "Version " + (Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0");

    public string ThemeGlyph => AppServices.Theme.IsDark ? "\uE706" : "\uE708";

    public HomeViewModel Home => GetPage<HomeViewModel>(PageKind.Home);
    public CreateArchiveViewModel Create => GetPage<CreateArchiveViewModel>(PageKind.Create);
    public CompressFilesViewModel Compress => GetPage<CompressFilesViewModel>(PageKind.Compress);
    public ExtractViewModel Extract => GetPage<ExtractViewModel>(PageKind.Extract);
    public ArchiveBrowserViewModel Browser => GetPage<ArchiveBrowserViewModel>(PageKind.Browser);

    partial void OnSelectedNavItemChanged(NavItem? value)
    {
        if (value is null)
        {
            return;
        }

        var page = GetPage(value.Kind);
        CurrentPage = page;
        (page as IPageViewModel)?.OnNavigatedTo();
    }

    public void Navigate(PageKind kind) => SelectedNavItem = NavItems.First(n => n.Kind == kind);

    [RelayCommand]
    private void NavigateTo(PageKind kind) => Navigate(kind);

    [RelayCommand]
    private void ToggleTheme()
    {
        var next = AppServices.Theme.IsDark ? AppTheme.Light : AppTheme.Dark;
        AppServices.Settings.Update(s => s.Theme = next);
        AppServices.Theme.Apply(next);
    }

    [RelayCommand]
    private async Task OpenArchive()
    {
        var path = AppServices.Dialogs.PickArchive();
        if (path is not null)
        {
            await OpenArchiveAsync(path);
        }
    }

    [RelayCommand]
    private async Task Drop(string[]? paths)
    {
        if (paths is { Length: > 0 })
        {
            await HandleDropAsync(paths);
        }
    }

    // ------------------------------------------------ cross-page actions

    public async Task OpenArchiveAsync(string path)
    {
        Navigate(PageKind.Browser);
        await Browser.LoadAsync(path);
    }

    public void StartCreate(IEnumerable<string> paths)
    {
        Navigate(PageKind.Create);
        Create.AddPaths(paths);
    }

    public void StartCompress(IEnumerable<string> paths)
    {
        Navigate(PageKind.Compress);
        Compress.AddPaths(paths);
    }

    public async Task StartExtractAsync(string archivePath)
    {
        Navigate(PageKind.Extract);
        await Extract.LoadArchiveAsync(archivePath);
    }

    /// <summary>Files dropped anywhere on the window: one archive opens; anything else is compressed.</summary>
    public async Task HandleDropAsync(IReadOnlyList<string> paths)
    {
        if (paths.Count == 1 && System.IO.File.Exists(paths[0]) && ArchiveFormatInfo.HasArchiveExtension(paths[0]))
        {
            await OpenArchiveAsync(paths[0]);
        }
        else
        {
            StartCreate(paths);
        }
    }

    private T GetPage<T>(PageKind kind) where T : class => (T)GetPage(kind);

    private object GetPage(PageKind kind)
    {
        if (_pages.TryGetValue(kind, out var page))
        {
            return page;
        }

        page = kind switch
        {
            PageKind.Home => new HomeViewModel(this),
            PageKind.Create => new CreateArchiveViewModel(this),
            PageKind.Compress => new CompressFilesViewModel(this),
            PageKind.Extract => new ExtractViewModel(this),
            PageKind.Browser => new ArchiveBrowserViewModel(this),
            PageKind.Recent => new RecentFilesViewModel(this),
            PageKind.History => new HistoryViewModel(),
            PageKind.Settings => new SettingsViewModel(),
            PageKind.Help => new HelpViewModel(),
            PageKind.About => new AboutViewModel(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        _pages[kind] = page;
        return page;
    }
}

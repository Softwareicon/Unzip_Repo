using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZipMaster.App.Services;
using ZipMaster.Core.Models;
using ZipMaster.Core.Persistence;
using ZipMaster.Core.Utilities;

namespace ZipMaster.App.ViewModels;

public sealed partial class HomeViewModel : ObservableObject, IPageViewModel
{
    private readonly MainViewModel _main;

    public HomeViewModel(MainViewModel main)
    {
        _main = main;
        AppServices.History.Changed += (_, _) => Application.Current?.Dispatcher.BeginInvoke(new Action(Refresh));
        AppServices.Settings.Changed += (_, _) => OnPropertyChanged(nameof(QuickSettingsText));
        Refresh();
    }

    public ObservableCollection<RecentArchive> RecentArchives { get; } = new();
    public ObservableCollection<ExtractionRecord> RecentExtractions { get; } = new();

    [ObservableProperty] private string _archivesCreated = "0";
    [ObservableProperty] private string _archivesExtracted = "0";
    [ObservableProperty] private string _filesProcessed = "0";
    [ObservableProperty] private string _spaceSaved = "0 B";

    public string Greeting
    {
        get
        {
            var hour = DateTime.Now.Hour;
            return hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening";
        }
    }

    public string QuickSettingsText
    {
        get
        {
            var s = AppServices.Settings.Current;
            var overwrite = Options.Overwrite.First(o => o.Value == s.DefaultOverwriteMode).Name;
            return $"Compression: {s.DefaultCompressionLevel.DisplayName()}  ·  Theme: {s.Theme}  ·  Existing files: {overwrite}";
        }
    }

    public void OnNavigatedTo()
    {
        Refresh();
        OnPropertyChanged(nameof(Greeting));
    }

    private void Refresh()
    {
        var history = AppServices.History;
        RecentArchives.Clear();
        foreach (var item in history.RecentArchives.Take(5))
        {
            RecentArchives.Add(item);
        }

        RecentExtractions.Clear();
        foreach (var item in history.RecentExtractions.Take(5))
        {
            RecentExtractions.Add(item);
        }

        var stats = history.Statistics;
        ArchivesCreated = stats.ArchivesCreated.ToString("N0");
        ArchivesExtracted = stats.ArchivesExtracted.ToString("N0");
        FilesProcessed = (stats.FilesCompressed + stats.FilesExtracted).ToString("N0");
        SpaceSaved = SizeFormatter.Format(stats.BytesSaved);
    }

    [RelayCommand]
    private void CreateArchive() => _main.Navigate(PageKind.Create);

    [RelayCommand]
    private void CompressFiles() => _main.Navigate(PageKind.Compress);

    [RelayCommand]
    private async Task ExtractArchive()
    {
        var path = AppServices.Dialogs.PickArchive("Choose an archive to extract");
        if (path is not null)
        {
            await _main.StartExtractAsync(path);
        }
        else
        {
            _main.Navigate(PageKind.Extract);
        }
    }

    [RelayCommand]
    private async Task OpenArchive()
    {
        var path = AppServices.Dialogs.PickArchive();
        if (path is not null)
        {
            await _main.OpenArchiveAsync(path);
        }
    }

    [RelayCommand]
    private async Task OpenRecent(RecentArchive? item)
    {
        if (item is null)
        {
            return;
        }

        if (!File.Exists(item.Path))
        {
            if (AppServices.Dialogs.Confirm("Archive not found", $"\"{item.Path}\" no longer exists. Remove it from the list?", "Remove"))
            {
                AppServices.History.RemoveRecentArchive(item.Path);
            }

            return;
        }

        await _main.OpenArchiveAsync(item.Path);
    }

    [RelayCommand]
    private void OpenExtraction(ExtractionRecord? item)
    {
        if (item is null)
        {
            return;
        }

        if (Directory.Exists(item.Destination))
        {
            ShellLauncher.OpenFolder(item.Destination);
        }
        else
        {
            AppServices.Dialogs.ShowMessage("Folder not found", $"\"{item.Destination}\" no longer exists.", Views.Dialogs.MessageKind.Warning);
        }
    }

    [RelayCommand]
    private void ViewAllRecent() => _main.Navigate(PageKind.Recent);

    [RelayCommand]
    private void OpenSettings() => _main.Navigate(PageKind.Settings);

    [RelayCommand]
    private async Task Drop(string[]? paths)
    {
        if (paths is { Length: > 0 })
        {
            await _main.HandleDropAsync(paths);
        }
    }
}

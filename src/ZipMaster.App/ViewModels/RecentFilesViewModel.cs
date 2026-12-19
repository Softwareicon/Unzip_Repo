using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZipMaster.App.Services;
using ZipMaster.App.Views.Dialogs;
using ZipMaster.Core.Persistence;

namespace ZipMaster.App.ViewModels;

public sealed partial class RecentFilesViewModel : ObservableObject, IPageViewModel
{
    private readonly MainViewModel _main;

    public RecentFilesViewModel(MainViewModel main)
    {
        _main = main;
        AppServices.History.Changed += (_, _) => Application.Current?.Dispatcher.BeginInvoke(new Action(Refresh));
        Refresh();
    }

    public ObservableCollection<RecentArchive> RecentArchives { get; } = new();
    public ObservableCollection<ExtractionRecord> RecentExtractions { get; } = new();

    [ObservableProperty] private bool _rememberRecent;

    public void OnNavigatedTo() => Refresh();

    private void Refresh()
    {
        RememberRecent = AppServices.Settings.Current.RememberRecentArchives;
        RecentArchives.Clear();
        foreach (var item in AppServices.History.RecentArchives)
        {
            RecentArchives.Add(item);
        }

        RecentExtractions.Clear();
        foreach (var item in AppServices.History.RecentExtractions)
        {
            RecentExtractions.Add(item);
        }
    }

    private static bool EnsureExists(RecentArchive item)
    {
        if (File.Exists(item.Path))
        {
            return true;
        }

        if (AppServices.Dialogs.Confirm("Archive not found", $"\"{item.Path}\" no longer exists. Remove it from the list?", "Remove"))
        {
            AppServices.History.RemoveRecentArchive(item.Path);
        }

        return false;
    }

    [RelayCommand]
    private async Task Open(RecentArchive? item)
    {
        if (item is not null && EnsureExists(item))
        {
            await _main.OpenArchiveAsync(item.Path);
        }
    }

    [RelayCommand]
    private async Task Extract(RecentArchive? item)
    {
        if (item is not null && EnsureExists(item))
        {
            await _main.StartExtractAsync(item.Path);
        }
    }

    [RelayCommand]
    private void ShowInFolder(RecentArchive? item)
    {
        if (item is not null)
        {
            ShellLauncher.ShowInExplorer(item.Path);
        }
    }

    [RelayCommand]
    private void Remove(RecentArchive? item)
    {
        if (item is not null)
        {
            AppServices.History.RemoveRecentArchive(item.Path);
        }
    }

    [RelayCommand]
    private void OpenDestination(ExtractionRecord? item)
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
            AppServices.Dialogs.ShowMessage("Folder not found", $"\"{item.Destination}\" no longer exists.", MessageKind.Warning);
        }
    }

    [RelayCommand]
    private void RemoveExtraction(ExtractionRecord? item)
    {
        if (item is not null)
        {
            AppServices.History.RemoveRecentExtraction(item);
        }
    }

    [RelayCommand]
    private void ClearAll()
    {
        if (AppServices.Dialogs.Confirm("Clear recent files?",
                "The lists of recent archives and recently extracted files will be cleared. No files are deleted.", "Clear"))
        {
            AppServices.History.ClearHistory(includeStatistics: false);
        }
    }

    [RelayCommand]
    private void OpenSettings() => _main.Navigate(PageKind.Settings);
}

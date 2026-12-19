using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZipMaster.App.Services;
using ZipMaster.Core.Models;
using ZipMaster.Core.Persistence;
using ZipMaster.Core.Utilities;

namespace ZipMaster.App.ViewModels;

public sealed record HistoryRow(
    string When,
    string Operation,
    string Glyph,
    string Archive,
    string ArchivePath,
    string Files,
    string Original,
    string Compressed,
    string Saved,
    string Duration,
    string Status,
    OperationStatus StatusKind,
    string Message);

public sealed partial class HistoryViewModel : ObservableObject, IPageViewModel
{
    public HistoryViewModel()
    {
        AppServices.History.Changed += (_, _) => Application.Current?.Dispatcher.BeginInvoke(new Action(Refresh));
        Refresh();
    }

    public ObservableCollection<HistoryRow> Rows { get; } = new();

    [ObservableProperty] private string _totalArchives = "0";
    [ObservableProperty] private string _totalExtracted = "0";
    [ObservableProperty] private string _totalOriginal = "0 B";
    [ObservableProperty] private string _totalSaved = "0 B";
    [ObservableProperty] private string _averageSaving = "0%";

    public void OnNavigatedTo() => Refresh();

    private void Refresh()
    {
        var culture = CultureInfo.CurrentCulture;
        Rows.Clear();
        foreach (var record in AppServices.History.Operations)
        {
            Rows.Add(ToRow(record, culture));
        }

        var stats = AppServices.History.Statistics;
        TotalArchives = stats.ArchivesCreated.ToString("N0", culture);
        TotalExtracted = stats.ArchivesExtracted.ToString("N0", culture);
        TotalOriginal = SizeFormatter.Format(stats.TotalOriginalBytes);
        TotalSaved = SizeFormatter.Format(stats.BytesSaved);
        AverageSaving = stats.TotalOriginalBytes > 0
            ? (stats.BytesSaved * 100.0 / stats.TotalOriginalBytes).ToString("0.#", culture) + "%"
            : "0%";
    }

    private static HistoryRow ToRow(OperationRecord r, CultureInfo culture)
    {
        var (name, glyph) = r.Kind switch
        {
            OperationKind.Create => ("Create archive", "\uE710"),
            OperationKind.Compress => ("Compress files", "\uE7B8"),
            OperationKind.Extract => ("Extract", "\uE896"),
            OperationKind.Add => ("Add files", "\uE710"),
            OperationKind.Delete => ("Delete entries", "\uE74D"),
            OperationKind.Rename => ("Rename entry", "\uE8AC"),
            OperationKind.Test => ("Test archive", "\uE9D9"),
            _ => (r.Kind.ToString(), "\uE7B8"),
        };

        var status = r.Status switch
        {
            OperationStatus.Success => "Completed",
            OperationStatus.CompletedWithWarnings => "Completed with warnings",
            OperationStatus.Cancelled => "Cancelled",
            _ => "Failed",
        };

        var isCompression = r.Kind is OperationKind.Create or OperationKind.Compress;
        return new HistoryRow(
            r.When.ToString("g", culture),
            name,
            glyph,
            r.ArchiveName,
            r.ArchivePath,
            r.FileCount > 0 ? r.FileCount.ToString("N0", culture) : "—",
            r.OriginalBytes > 0 ? SizeFormatter.Format(r.OriginalBytes) : "—",
            r.CompressedBytes > 0 ? SizeFormatter.Format(r.CompressedBytes) : "—",
            isCompression && r.OriginalBytes > 0 ? r.SavedPercent.ToString("0.#", culture) + "%" : "—",
            r.DurationSeconds > 0 ? SizeFormatter.FormatDuration(TimeSpan.FromSeconds(r.DurationSeconds)) : "—",
            status,
            r.Status,
            r.Message);
    }

    [RelayCommand]
    private void Clear()
    {
        if (AppServices.Dialogs.Confirm("Clear compression history?",
                "All history entries and statistics will be removed. Archives and files are not affected.", "Clear history",
                destructive: true))
        {
            AppServices.History.ClearHistory(includeStatistics: true);
        }
    }

    [RelayCommand]
    private void ShowArchive(HistoryRow? row)
    {
        if (row is not null)
        {
            ShellLauncher.ShowInExplorer(row.ArchivePath);
        }
    }
}

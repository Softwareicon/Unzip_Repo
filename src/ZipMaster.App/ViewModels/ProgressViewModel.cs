using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZipMaster.App.Services;
using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.App.ViewModels;

public enum ResultKind
{
    None,
    Success,
    Warning,
    Error,
    Cancelled,
}

public sealed record StatItem(string Label, string Value, bool Highlight = false);

/// <summary>State of the progress window: live progress while running, then the result.</summary>
public sealed partial class ProgressViewModel : ObservableObject
{
    private readonly DispatcherTimer _timer;
    private OperationProgress? _last;
    private DateTime _started = DateTime.Now;

    public ProgressViewModel(string title, string subtitle)
    {
        _title = title;
        _subtitle = subtitle;
        _operation = "Preparing…";
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += (_, _) => RefreshTimes();
        _timer.Start();
    }

    public event Action? CancelRequested;
    public event Action? CloseRequested;

    [ObservableProperty] private string _title;
    [ObservableProperty] private string _subtitle;
    [ObservableProperty] private string _operation;
    [ObservableProperty] private string _currentFile = string.Empty;
    [ObservableProperty] private double _percent;
    [ObservableProperty] private string _percentText = "0%";
    [ObservableProperty] private string _filesText = string.Empty;
    [ObservableProperty] private string _totalSizeText = "—";
    [ObservableProperty] private string _processedText = "—";
    [ObservableProperty] private string _elapsedText = "0:00";
    [ObservableProperty] private string _remainingText = "Calculating…";
    [ObservableProperty] private string _speedText = "—";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCompleted))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isRunning = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isCancelling;

    [ObservableProperty] private ResultKind _resultKind;
    [ObservableProperty] private string _resultTitle = string.Empty;
    [ObservableProperty] private string _resultMessage = string.Empty;
    [ObservableProperty] private string? _folderToOpen;
    [ObservableProperty] private string? _fileToShow;
    [ObservableProperty] private string _note = string.Empty;

    public bool IsCompleted => !IsRunning;

    public ObservableCollection<StatItem> Stats { get; } = new();
    public ObservableCollection<string> Warnings { get; } = new();

    public void Report(OperationProgress progress)
    {
        _last = progress;
        Operation = progress.Operation;
        CurrentFile = progress.CurrentFile ?? string.Empty;
        Percent = progress.Percent;
        PercentText = progress.Percent.ToString("0", CultureInfo.CurrentCulture) + "%";
        FilesText = progress.TotalFiles > 0
            ? $"{progress.CompletedFiles:N0} of {progress.TotalFiles:N0}"
            : $"{progress.CompletedFiles:N0}";
        TotalSizeText = progress.TotalBytes > 0 ? SizeFormatter.Format(progress.TotalBytes) : "—";
        ProcessedText = SizeFormatter.Format(progress.DataBytes);
        RefreshTimes();
    }

    private void RefreshTimes()
    {
        if (!IsRunning)
        {
            return;
        }

        var elapsed = _last?.Elapsed ?? DateTime.Now - _started;
        ElapsedText = SizeFormatter.FormatDuration(elapsed);
        if (_last is { } last)
        {
            RemainingText = last.Remaining is { } remaining ? "About " + FormatRemaining(remaining) : "Calculating…";
            SpeedText = SizeFormatter.FormatSpeed(last.BytesPerSecond);
        }
    }

    private static string FormatRemaining(TimeSpan remaining)
    {
        if (remaining.TotalSeconds < 5)
        {
            return "a few seconds";
        }

        if (remaining.TotalMinutes < 1)
        {
            return $"{(int)Math.Ceiling(remaining.TotalSeconds / 5) * 5} seconds";
        }

        return remaining.TotalHours >= 1
            ? $"{(int)remaining.TotalHours} h {remaining.Minutes} min"
            : $"{(int)remaining.TotalMinutes} min {remaining.Seconds} s";
    }

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        IsCancelling = true;
        Operation = "Cancelling…";
        CancelRequested?.Invoke();
    }

    private bool CanCancel() => IsRunning && !IsCancelling;

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke();

    [RelayCommand]
    private void OpenFolder()
    {
        ShellLauncher.OpenFolder(FolderToOpen);
        CloseRequested?.Invoke();
    }

    [RelayCommand]
    private void ShowFile()
    {
        ShellLauncher.ShowInExplorer(FileToShow);
        CloseRequested?.Invoke();
    }

    private void Finish(ResultKind kind, string title, string message)
    {
        _timer.Stop();
        IsRunning = false;
        ResultKind = kind;
        ResultTitle = title;
        ResultMessage = message;
        Percent = kind == ResultKind.Success || kind == ResultKind.Warning ? 100 : Percent;
    }

    public void ShowSummary(OperationSummary summary)
    {
        Stats.Clear();
        Warnings.Clear();
        foreach (var warning in summary.Warnings)
        {
            Warnings.Add(warning);
        }

        var kind = summary.Status switch
        {
            OperationStatus.Success => ResultKind.Success,
            OperationStatus.CompletedWithWarnings => ResultKind.Warning,
            OperationStatus.Cancelled => ResultKind.Cancelled,
            _ => ResultKind.Error,
        };

        var time = SizeFormatter.FormatDuration(summary.Duration);
        string message;
        switch (summary.Kind)
        {
            case OperationKind.Create:
            case OperationKind.Compress:
            case OperationKind.Add:
                Stats.Add(new StatItem("Original size", SizeFormatter.Format(summary.OriginalBytes)));
                Stats.Add(new StatItem(summary.Kind == OperationKind.Add ? "Archive size" : "Compressed size",
                    SizeFormatter.Format(summary.CompressedBytes)));
                if (summary.Kind != OperationKind.Add)
                {
                    if (summary.SpaceSaved >= 0)
                    {
                        Stats.Add(new StatItem("Space saved", SizeFormatter.Format(summary.SpaceSaved), Highlight: true));
                        Stats.Add(new StatItem("Compression", summary.SavingsPercent.ToString("0.#", CultureInfo.CurrentCulture) + "% smaller", Highlight: true));
                    }
                    else
                    {
                        Stats.Add(new StatItem("Space saved", "None — archive is " + SizeFormatter.Format(-summary.SpaceSaved) + " larger"));
                        Stats.Add(new StatItem("Compression", "0% (files were already compressed)"));
                    }

                    Stats.Add(new StatItem("Compression ratio", summary.CompressionRatio > 0
                        ? summary.CompressionRatio.ToString("0.00", CultureInfo.CurrentCulture) + " : 1"
                        : "—"));
                }

                Stats.Add(new StatItem("Files", summary.ProcessedFiles.ToString("N0", CultureInfo.CurrentCulture) +
                                                (summary.SkippedFiles > 0 ? $" ({summary.SkippedFiles:N0} skipped)" : string.Empty)));
                Stats.Add(new StatItem("Processing time", time));
                message = summary.ArchivePath is { } archive ? Path.GetFileName(archive) : string.Empty;
                FileToShow = summary.ArchivePath;
                FolderToOpen = null;
                if (summary.Kind != OperationKind.Add && summary.SpaceSaved >= 0 && summary.SavingsPercent < 5 && summary.OriginalBytes > 0)
                {
                    Note = "The files are already compressed (for example photos, videos, music or Office documents), so the archive is only slightly smaller. Your files were packaged safely and were not changed.";
                }

                break;

            case OperationKind.Extract:
                Stats.Add(new StatItem("Files extracted", summary.ProcessedFiles.ToString("N0", CultureInfo.CurrentCulture), Highlight: true));
                if (summary.FolderCount > 0)
                {
                    Stats.Add(new StatItem("Folders created", summary.FolderCount.ToString("N0", CultureInfo.CurrentCulture)));
                }

                Stats.Add(new StatItem("Total size", SizeFormatter.Format(summary.OriginalBytes)));
                if (summary.SkippedFiles > 0)
                {
                    Stats.Add(new StatItem("Skipped", summary.SkippedFiles.ToString("N0", CultureInfo.CurrentCulture)));
                }

                if (summary.FailedFiles > 0)
                {
                    Stats.Add(new StatItem("Failed", summary.FailedFiles.ToString("N0", CultureInfo.CurrentCulture)));
                }

                if (summary.BlockedEntries > 0)
                {
                    Stats.Add(new StatItem("Blocked (unsafe)", summary.BlockedEntries.ToString("N0", CultureInfo.CurrentCulture)));
                }

                Stats.Add(new StatItem("Processing time", time));
                message = "Extracted to " + summary.DestinationPath;
                FolderToOpen = summary.DestinationPath;
                FileToShow = null;
                break;

            default:
                Stats.Add(new StatItem("Items", summary.ProcessedFiles.ToString("N0", CultureInfo.CurrentCulture)));
                Stats.Add(new StatItem("Archive size", SizeFormatter.Format(summary.CompressedBytes)));
                Stats.Add(new StatItem("Processing time", time));
                message = summary.ArchivePath is { } path ? Path.GetFileName(path) : string.Empty;
                FileToShow = summary.ArchivePath;
                break;
        }

        Finish(kind, summary.Title, message);
    }

    public void ShowIntegrity(IntegrityReport report)
    {
        Stats.Clear();
        Warnings.Clear();
        Stats.Add(new StatItem("Format", ArchiveFormatInfo.DisplayName(report.Format)));
        Stats.Add(new StatItem("Files tested", report.TestedEntries.ToString("N0", CultureInfo.CurrentCulture)));
        Stats.Add(new StatItem("Passed", report.PassedEntries.ToString("N0", CultureInfo.CurrentCulture), Highlight: report.IsHealthy));
        Stats.Add(new StatItem("Data verified", SizeFormatter.Format(report.TestedBytes)));
        Stats.Add(new StatItem("Processing time", SizeFormatter.FormatDuration(report.Duration)));
        foreach (var problem in report.Problems)
        {
            Warnings.Add(problem);
        }

        if (report.UnverifiableEntries > 0)
        {
            Note = $"{report.UnverifiableEntries:N0} file(s) have no stored CRC checksum (for example AES-encrypted entries or TAR files). " +
                   "They were fully decompressed without errors.";
        }

        FileToShow = report.ArchivePath;
        Finish(report.IsHealthy ? ResultKind.Success : ResultKind.Error,
            report.IsHealthy ? "No errors found" : $"{report.Problems.Count} problem(s) found",
            report.IsHealthy ? "The archive is intact. All files passed the integrity test." : "The archive is damaged. See the details below.");
    }

    public void ShowError(Exception ex)
    {
        Stats.Clear();
        var title = ex switch
        {
            InsufficientStorageException => "Not enough disk space",
            CorruptArchiveException => "The archive could not be read",
            UnsupportedArchiveException => "Not supported",
            _ => "The operation failed",
        };
        Finish(ResultKind.Error, title, ex is ZipMasterException ? ex.Message : ex.Message);
    }

    public void ShowCancelled()
    {
        Stats.Clear();
        Finish(ResultKind.Cancelled, "Operation cancelled", "No changes were left half-finished.");
    }
}

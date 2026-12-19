using System.Diagnostics;
using ZipMaster.Core.Models;

namespace ZipMaster.Core.Utilities;

/// <summary>
/// Tracks progress of one operation and reports throttled snapshots (about 15 per second)
/// so that very large operations never flood the UI thread.
/// </summary>
public sealed class ProgressTracker
{
    private static readonly long ReportIntervalTicks = Stopwatch.Frequency / 15;

    private readonly IProgress<OperationProgress>? _progress;
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private long _lastReport = long.MinValue;

    public ProgressTracker(string operation, IProgress<OperationProgress>? progress)
    {
        Operation = operation;
        _progress = progress;
    }

    public string Operation { get; set; }
    public int TotalFiles { get; set; }
    public long TotalBytes { get; set; }
    public int CompletedFiles { get; private set; }
    public long ProcessedBytes { get; private set; }
    public long DataBytes { get; private set; }
    public string? CurrentFile { get; private set; }
    public TimeSpan Elapsed => _stopwatch.Elapsed;

    /// <summary>
    /// When set, progress is measured by this function (e.g. the read position inside a compressed
    /// stream) instead of by uncompressed bytes.
    /// </summary>
    public Func<long>? ExternalPosition { get; set; }

    public void BeginFile(string name)
    {
        CurrentFile = name;
        Report(force: false);
    }

    public void AddBytes(long count)
    {
        DataBytes += count;
        if (ExternalPosition is null)
        {
            ProcessedBytes += count;
        }

        Report(force: false);
    }

    public void CompleteFile()
    {
        CompletedFiles++;
        Report(force: false);
    }

    public void SkipFile(long size)
    {
        CompletedFiles++;
        if (ExternalPosition is null && size > 0)
        {
            ProcessedBytes += size;
        }

        Report(force: false);
    }

    public void ReportNow() => Report(force: true);

    public OperationProgress Snapshot()
    {
        var processed = ExternalPosition is { } position ? position() : ProcessedBytes;
        return new OperationProgress
        {
            Operation = Operation,
            CurrentFile = CurrentFile,
            TotalFiles = TotalFiles,
            CompletedFiles = CompletedFiles,
            TotalBytes = TotalBytes,
            ProcessedBytes = Math.Min(processed, TotalBytes > 0 ? TotalBytes : processed),
            DataBytes = DataBytes,
            Elapsed = _stopwatch.Elapsed,
        };
    }

    private void Report(bool force)
    {
        if (_progress is null)
        {
            return;
        }

        var now = _stopwatch.ElapsedTicks;
        if (!force && now - _lastReport < ReportIntervalTicks)
        {
            return;
        }

        _lastReport = now;
        _progress.Report(Snapshot());
    }
}

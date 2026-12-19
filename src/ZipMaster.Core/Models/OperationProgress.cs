namespace ZipMaster.Core.Models;

/// <summary>A snapshot of a running operation, reported to the UI.</summary>
public sealed record OperationProgress
{
    public required string Operation { get; init; }
    public string? CurrentFile { get; init; }
    public int TotalFiles { get; init; }
    public int CompletedFiles { get; init; }

    /// <summary>Total amount of work in bytes (0 when unknown).</summary>
    public long TotalBytes { get; init; }

    /// <summary>Bytes processed so far.</summary>
    public long ProcessedBytes { get; init; }

    /// <summary>Uncompressed bytes read or written so far (shown as "processed size").</summary>
    public long DataBytes { get; init; }

    public TimeSpan Elapsed { get; init; }

    public double Percent => TotalBytes > 0
        ? Math.Clamp(ProcessedBytes * 100.0 / TotalBytes, 0, 100)
        : TotalFiles > 0 ? Math.Clamp(CompletedFiles * 100.0 / TotalFiles, 0, 100) : 0;

    /// <summary>Estimated time remaining, or null when it cannot be estimated yet.</summary>
    public TimeSpan? Remaining
    {
        get
        {
            var fraction = Percent / 100.0;
            if (fraction < 0.005 || Elapsed.TotalSeconds < 0.75)
            {
                return null;
            }

            var totalSeconds = Elapsed.TotalSeconds / fraction;
            var remaining = totalSeconds - Elapsed.TotalSeconds;
            return remaining < 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(remaining);
        }
    }

    /// <summary>Throughput in bytes per second.</summary>
    public double BytesPerSecond => Elapsed.TotalSeconds > 0.2 ? DataBytes / Elapsed.TotalSeconds : 0;
}

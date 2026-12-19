namespace ZipMaster.Core.Models;

/// <summary>Per-file compression result (shown in the Compress Files report).</summary>
public sealed class EntryCompressionResult
{
    public required string Name { get; init; }
    public long OriginalSize { get; init; }
    public long CompressedSize { get; init; }
    public string Category { get; init; } = string.Empty;
    public bool AlreadyCompressed { get; init; }

    public long Saved => OriginalSize - CompressedSize;
    public double SavedPercent => OriginalSize > 0 ? Math.Max(0, Saved * 100.0 / OriginalSize) : 0;
}

/// <summary>Everything the UI needs to show after an operation finished.</summary>
public sealed class OperationSummary
{
    public OperationKind Kind { get; set; }
    public string Title { get; set; } = string.Empty;
    public OperationStatus Status { get; set; } = OperationStatus.Success;
    public string? ErrorMessage { get; set; }

    public string? ArchivePath { get; set; }
    public string? DestinationPath { get; set; }

    public int TotalFiles { get; set; }
    public int ProcessedFiles { get; set; }
    public int SkippedFiles { get; set; }
    public int FolderCount { get; set; }
    public int BlockedEntries { get; set; }
    public int FailedFiles { get; set; }

    /// <summary>Total size of the original (uncompressed) files.</summary>
    public long OriginalBytes { get; set; }

    /// <summary>Size of the archive file on disk (create) or packed size of extracted entries.</summary>
    public long CompressedBytes { get; set; }

    public TimeSpan Duration { get; set; }

    public List<string> Warnings { get; } = new();
    public List<EntryCompressionResult> EntryResults { get; } = new();

    public bool Succeeded => Status is OperationStatus.Success or OperationStatus.CompletedWithWarnings;

    /// <summary>Bytes saved by compression (negative when the archive is larger than the files).</summary>
    public long SpaceSaved => OriginalBytes - CompressedBytes;

    /// <summary>Percentage of space saved (0-100).</summary>
    public double SavingsPercent => OriginalBytes > 0 ? Math.Max(0, SpaceSaved * 100.0 / OriginalBytes) : 0;

    /// <summary>Original size divided by compressed size, e.g. 3.2 means "3.2 : 1".</summary>
    public double CompressionRatio => CompressedBytes > 0 ? (double)OriginalBytes / CompressedBytes : 0;

    /// <summary>Compressed size as a percentage of the original size.</summary>
    public double CompressedPercentOfOriginal => OriginalBytes > 0 ? CompressedBytes * 100.0 / OriginalBytes : 0;

    public void AddWarning(string message)
    {
        if (Warnings.Count < 500)
        {
            Warnings.Add(message);
        }
        else if (Warnings.Count == 500)
        {
            Warnings.Add("Further warnings were omitted.");
        }

        if (Status == OperationStatus.Success)
        {
            Status = OperationStatus.CompletedWithWarnings;
        }
    }
}

/// <summary>Result of an integrity test.</summary>
public sealed class IntegrityReport
{
    public required string ArchivePath { get; init; }
    public ArchiveFormat Format { get; init; }
    public int TestedEntries { get; set; }
    public int PassedEntries { get; set; }
    public int UnverifiableEntries { get; set; }
    public long TestedBytes { get; set; }
    public TimeSpan Duration { get; set; }
    public List<string> Problems { get; } = new();
    public bool IsHealthy => Problems.Count == 0;
}

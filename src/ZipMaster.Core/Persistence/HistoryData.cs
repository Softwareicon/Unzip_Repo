using ZipMaster.Core.Models;

namespace ZipMaster.Core.Persistence;

public sealed class RecentArchive
{
    public string Path { get; set; } = string.Empty;
    public ArchiveFormat Format { get; set; }
    public long SizeBytes { get; set; }
    public DateTime LastUsed { get; set; }

    public string Name => System.IO.Path.GetFileName(Path);
    public string Folder => System.IO.Path.GetDirectoryName(Path) ?? string.Empty;
}

public sealed class ExtractionRecord
{
    public string ArchivePath { get; set; } = string.Empty;
    public string Destination { get; set; } = string.Empty;
    public int FileCount { get; set; }
    public long Bytes { get; set; }
    public DateTime When { get; set; }

    public string ArchiveName => System.IO.Path.GetFileName(ArchivePath);
}

public sealed class OperationRecord
{
    public DateTime When { get; set; }
    public OperationKind Kind { get; set; }
    public OperationStatus Status { get; set; }
    public string ArchivePath { get; set; } = string.Empty;
    public int FileCount { get; set; }
    public long OriginalBytes { get; set; }
    public long CompressedBytes { get; set; }
    public double DurationSeconds { get; set; }
    public string Message { get; set; } = string.Empty;

    public string ArchiveName => System.IO.Path.GetFileName(ArchivePath);
    public long SpaceSaved => Math.Max(0, OriginalBytes - CompressedBytes);
    public double SavedPercent => OriginalBytes > 0 ? Math.Max(0, (OriginalBytes - CompressedBytes) * 100.0 / OriginalBytes) : 0;
}

public sealed class AppStatistics
{
    public int ArchivesCreated { get; set; }
    public int ArchivesExtracted { get; set; }
    public long FilesCompressed { get; set; }
    public long FilesExtracted { get; set; }
    public long TotalOriginalBytes { get; set; }
    public long TotalCompressedBytes { get; set; }
    public long BytesSaved => Math.Max(0, TotalOriginalBytes - TotalCompressedBytes);
}

public sealed class HistoryData
{
    public List<RecentArchive> RecentArchives { get; set; } = new();
    public List<ExtractionRecord> RecentExtractions { get; set; } = new();
    public List<OperationRecord> Operations { get; set; } = new();
    public AppStatistics Statistics { get; set; } = new();
}

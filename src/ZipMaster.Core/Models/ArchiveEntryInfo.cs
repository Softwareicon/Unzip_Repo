namespace ZipMaster.Core.Models;

/// <summary>One file or folder stored inside an archive.</summary>
public sealed class ArchiveEntryInfo
{
    /// <summary>Normalised path inside the archive: forward slashes, no leading "./" or "/", no trailing slash.</summary>
    public required string Path { get; init; }

    /// <summary>The raw key as stored in the archive (used to look the entry up again).</summary>
    public string RawKey { get; init; } = string.Empty;

    public bool IsDirectory { get; init; }

    /// <summary>Uncompressed size in bytes, or -1 when the archive does not store it.</summary>
    public long Size { get; init; }

    /// <summary>Compressed (packed) size in bytes, or -1 when unknown.</summary>
    public long CompressedSize { get; init; }

    public DateTime? Modified { get; init; }

    public bool IsEncrypted { get; init; }

    /// <summary>CRC-32 stored in the archive (0 when the format does not provide one).</summary>
    public long Crc { get; init; }

    /// <summary>Compression method as reported by the library, e.g. "Deflate", "None", "LZMA".</summary>
    public string CompressionMethod { get; init; } = string.Empty;

    /// <summary>Target of a symbolic/hard link entry (TAR). Links are never extracted.</summary>
    public string? LinkTarget { get; init; }

    public string Name
    {
        get
        {
            var slash = Path.LastIndexOf('/');
            return slash >= 0 ? Path[(slash + 1)..] : Path;
        }
    }

    public string ParentPath
    {
        get
        {
            var slash = Path.LastIndexOf('/');
            return slash >= 0 ? Path[..slash] : string.Empty;
        }
    }

    public string Extension => IsDirectory ? string.Empty : System.IO.Path.GetExtension(Name);

    public bool IsStored => CompressionMethod.Equals("None", StringComparison.OrdinalIgnoreCase)
                            || CompressionMethod.Equals("Stored", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => Path;
}

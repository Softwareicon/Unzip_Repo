namespace ZipMaster.Core.Models;

/// <summary>Result of reading an archive's table of contents.</summary>
public sealed class ArchiveContents
{
    public required string ArchivePath { get; init; }
    public required ArchiveFormat Format { get; init; }
    public required IReadOnlyList<ArchiveEntryInfo> Entries { get; init; }
    public long ArchiveFileSize { get; init; }
    public bool IsSolid { get; init; }

    /// <summary>True when sizes are known for every entry (false for some streamed formats).</summary>
    public bool SizesKnown { get; init; } = true;

    public bool HasEncryptedEntries => Entries.Any(e => e.IsEncrypted);
    public int FileCount => Entries.Count(e => !e.IsDirectory);

    /// <summary>Folder count, including folders that are only implied by file paths.</summary>
    public int FolderCount
    {
        get
        {
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Entries)
            {
                if (e.IsDirectory)
                {
                    folders.Add(e.Path);
                }

                var parent = e.ParentPath;
                while (!string.IsNullOrEmpty(parent))
                {
                    folders.Add(parent);
                    var slash = parent.LastIndexOf('/');
                    parent = slash >= 0 ? parent[..slash] : string.Empty;
                }
            }

            return folders.Count;
        }
    }

    public long TotalSize => Entries.Where(e => !e.IsDirectory && e.Size > 0).Sum(e => e.Size);
    public long TotalCompressedSize => Entries.Where(e => !e.IsDirectory && e.CompressedSize > 0).Sum(e => e.CompressedSize);

    /// <summary>Only ZIP archives can be modified (add, delete, rename).</summary>
    public bool CanModify => Format == ArchiveFormat.Zip;

    public string FormatDisplayName => ArchiveFormatInfo.DisplayName(Format);
}

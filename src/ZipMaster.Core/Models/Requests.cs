namespace ZipMaster.Core.Models;

/// <summary>Parameters for creating a new archive.</summary>
public sealed class CreateArchiveRequest
{
    public required IReadOnlyList<string> SourcePaths { get; init; }

    /// <summary>Full path of the archive to create (including extension).</summary>
    public required string DestinationPath { get; init; }

    public ArchiveFormat Format { get; init; } = ArchiveFormat.Zip;
    public CompressionLevelOption Level { get; init; } = CompressionLevelOption.Normal;

    /// <summary>Password for encryption (ZIP only). Null or empty = no encryption.</summary>
    public string? Password { get; init; }

    public ZipEncryptionMethod Encryption { get; init; } = ZipEncryptionMethod.Aes256;

    /// <summary>Keep sub-folder structure (true) or store every file at the archive root (false).</summary>
    public bool PreserveFolderStructure { get; init; } = true;

    /// <summary>Replace the destination if it already exists. When false an existing file causes an error.</summary>
    public bool OverwriteExisting { get; init; }

    /// <summary>Collect per-file compressed sizes for the report (slightly more work).</summary>
    public bool CollectEntryResults { get; init; }
}

/// <summary>Information passed to the UI when an extracted file already exists.</summary>
public sealed class FileConflict
{
    public required string EntryPath { get; init; }
    public required string ExistingPath { get; init; }
    public long ExistingSize { get; init; }
    public DateTime ExistingModified { get; init; }
    public long NewSize { get; init; }
    public DateTime? NewModified { get; init; }
}

/// <summary>The user's answer to a conflict, optionally applied to all remaining conflicts.</summary>
public readonly record struct ConflictResolution(ConflictDecision Decision, bool ApplyToAll);

/// <summary>Parameters for extracting an archive.</summary>
public sealed class ExtractRequest
{
    public required string ArchivePath { get; init; }
    public required string DestinationDirectory { get; init; }
    public string? Password { get; init; }

    /// <summary>Entry paths (files or folders) to extract. Null or empty = everything.</summary>
    public IReadOnlyCollection<string>? SelectedEntries { get; init; }

    /// <summary>When extracting from inside a folder of the archive, this prefix is removed from paths.</summary>
    public string? RelativeRoot { get; init; }

    public bool PreserveFolderStructure { get; init; } = true;
    public OverwriteMode OverwriteMode { get; init; } = OverwriteMode.Ask;

    /// <summary>Called (on a worker thread) when <see cref="OverwriteMode"/> is Ask and a file exists.</summary>
    public Func<FileConflict, ConflictResolution>? ConflictResolver { get; init; }
}

/// <summary>Parameters for adding files to (or updating) an existing ZIP archive.</summary>
public sealed class AddToArchiveRequest
{
    public required string ArchivePath { get; init; }
    public required IReadOnlyList<string> SourcePaths { get; init; }
    public AddMode Mode { get; init; } = AddMode.AddAndReplace;
    public CompressionLevelOption Level { get; init; } = CompressionLevelOption.Normal;

    /// <summary>Password of the archive (needed when it contains encrypted entries).</summary>
    public string? Password { get; init; }

    /// <summary>Encrypt the new entries with <see cref="Password"/>.</summary>
    public bool EncryptNewEntries { get; init; }

    public ZipEncryptionMethod Encryption { get; init; } = ZipEncryptionMethod.Aes256;

    /// <summary>Folder inside the archive that receives the files ("" = root).</summary>
    public string TargetFolder { get; init; } = string.Empty;

    public bool PreserveFolderStructure { get; init; } = true;
}

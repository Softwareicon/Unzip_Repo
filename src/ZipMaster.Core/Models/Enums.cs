namespace ZipMaster.Core.Models;

/// <summary>The five compression levels offered to the user.</summary>
public enum CompressionLevelOption
{
    Store = 0,
    Fastest = 1,
    Fast = 2,
    Normal = 3,
    Maximum = 4,
}

/// <summary>How ZIP entries are encrypted when a password is supplied.</summary>
public enum ZipEncryptionMethod
{
    /// <summary>WinZip-compatible AES-256 (AE-2). Strong, recommended.</summary>
    Aes256 = 0,

    /// <summary>Legacy "ZipCrypto". Weak, but opens in Windows Explorer and very old tools.</summary>
    ZipCrypto = 1,
}

/// <summary>What to do when a file that is being extracted already exists.</summary>
public enum OverwriteMode
{
    Ask = 0,
    Overwrite = 1,
    Skip = 2,
    KeepBoth = 3,
}

/// <summary>Answer given by the user for a single file name conflict.</summary>
public enum ConflictDecision
{
    Overwrite,
    Skip,
    KeepBoth,
    Cancel,
}

/// <summary>How files are merged into an existing ZIP archive.</summary>
public enum AddMode
{
    /// <summary>Add all files; entries with the same name are replaced.</summary>
    AddAndReplace = 0,

    /// <summary>Add new files and replace existing entries only when the file on disk is newer.</summary>
    UpdateNewerOnly = 1,
}

/// <summary>Formats ZIPMASTER can detect.</summary>
public enum ArchiveFormat
{
    Unknown = 0,
    Zip,
    Rar,
    SevenZip,
    Tar,
    TarGz,
    TarBz2,
    TarXz,
    GZip,
    BZip2,
    Xz,
}

/// <summary>Kinds of operations recorded in the history.</summary>
public enum OperationKind
{
    Create,
    Compress,
    Extract,
    Add,
    Delete,
    Rename,
    Test,
}

public enum OperationStatus
{
    Success,
    CompletedWithWarnings,
    Cancelled,
    Failed,
}

public enum AppTheme
{
    Light = 0,
    Dark = 1,
    System = 2,
}

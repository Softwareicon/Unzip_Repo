namespace ZipMaster.Core.Models;

/// <summary>Base class for errors that carry a message suitable for showing to the user.</summary>
public class ZipMasterException : Exception
{
    public ZipMasterException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}

/// <summary>The archive contains encrypted data but no password was supplied.</summary>
public sealed class PasswordRequiredException : ZipMasterException
{
    public PasswordRequiredException(string archivePath)
        : base($"\"{Path.GetFileName(archivePath)}\" is password protected. Enter the password to continue.")
    {
        ArchivePath = archivePath;
    }

    public string ArchivePath { get; }
}

/// <summary>The supplied password is wrong (or the encrypted data is damaged).</summary>
public sealed class WrongPasswordException : ZipMasterException
{
    public WrongPasswordException(string archivePath, Exception? inner = null)
        : base($"The password for \"{Path.GetFileName(archivePath)}\" is incorrect, or the encrypted data is damaged.", inner)
    {
        ArchivePath = archivePath;
    }

    public string ArchivePath { get; }
}

/// <summary>The archive is damaged, truncated or not an archive.</summary>
public sealed class CorruptArchiveException : ZipMasterException
{
    public CorruptArchiveException(string archivePath, string detail, Exception? inner = null)
        : base($"\"{Path.GetFileName(archivePath)}\" could not be read. The archive may be damaged or incomplete.\n\nDetails: {detail}", inner)
    {
        ArchivePath = archivePath;
    }

    public string ArchivePath { get; }
}

/// <summary>The format or compression method is not supported.</summary>
public sealed class UnsupportedArchiveException : ZipMasterException
{
    public UnsupportedArchiveException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}

/// <summary>Not enough free disk space for the operation.</summary>
public sealed class InsufficientStorageException : ZipMasterException
{
    public InsufficientStorageException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}

/// <summary>An operation tried to modify an archive format that is read-only in ZIPMASTER.</summary>
public sealed class ArchiveReadOnlyException : ZipMasterException
{
    public ArchiveReadOnlyException(ArchiveFormat format)
        : base($"{ArchiveFormatInfo.DisplayName(format)} archives can be opened and extracted, but only ZIP archives can be modified.")
    {
    }
}

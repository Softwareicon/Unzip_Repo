using ZipMaster.Core.Models;

namespace ZipMaster.Core.Utilities;

/// <summary>Classifies I/O errors and turns them into messages a user can act on.</summary>
public static class IoErrors
{
    private const int ErrorSharingViolation = 32;
    private const int ErrorLockViolation = 33;
    private const int ErrorHandleDiskFull = 39;
    private const int ErrorDiskFull = 112;

    public static bool IsLocked(Exception ex) =>
        ex is IOException && (ex.HResult & 0xFFFF) is ErrorSharingViolation or ErrorLockViolation;

    public static bool IsDiskFull(Exception ex)
    {
        if (ex is InsufficientStorageException)
        {
            return true;
        }

        if (ex is not IOException)
        {
            return false;
        }

        var code = ex.HResult & 0xFFFF;
        return code is ErrorHandleDiskFull or ErrorDiskFull ||
               ex.Message.Contains("not enough space", StringComparison.OrdinalIgnoreCase) ||
               ex.Message.Contains("No space left", StringComparison.OrdinalIgnoreCase) ||
               ex.Message.Contains("disk full", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A friendly description of an error that affected one file.</summary>
    public static string Describe(Exception ex, string path)
    {
        var name = Path.GetFileName(path.TrimEnd('/', '\\'));
        if (string.IsNullOrEmpty(name))
        {
            name = path;
        }

        return ex switch
        {
            _ when IsLocked(ex) => $"\"{name}\" is open in another program and could not be accessed. Close the program and try again.",
            _ when IsDiskFull(ex) => "There is not enough free disk space to complete the operation.",
            UnauthorizedAccessException => $"Access to \"{name}\" was denied. You may not have permission, or the file is read-only.",
            PathTooLongException => $"The path for \"{name}\" is too long for Windows.",
            FileNotFoundException => $"\"{name}\" was not found. It may have been moved or deleted.",
            DirectoryNotFoundException => $"The folder for \"{name}\" was not found.",
            ZipMasterException z => z.Message,
            _ => $"\"{name}\": {ex.Message}",
        };
    }

    /// <summary>Throws <see cref="InsufficientStorageException"/> when the drive clearly cannot hold <paramref name="requiredBytes"/>.</summary>
    public static void EnsureFreeSpace(string directory, long requiredBytes)
    {
        if (requiredBytes <= 0)
        {
            return;
        }

        long available;
        string driveName;
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(directory));
            if (string.IsNullOrEmpty(root) || root.StartsWith(@"\\", StringComparison.Ordinal))
            {
                return; // UNC/network paths: free space cannot be checked reliably.
            }

            var drive = new DriveInfo(root);
            if (!drive.IsReady)
            {
                return;
            }

            available = drive.AvailableFreeSpace;
            driveName = drive.Name;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return;
        }

        const long safetyMargin = 1024 * 1024; // 1 MB for file system overhead
        if (available < requiredBytes + safetyMargin)
        {
            throw new InsufficientStorageException(
                $"There is not enough free space on {driveName.TrimEnd('\\', '/')}.\n\n" +
                $"Required: {SizeFormatter.Format(requiredBytes)}\nAvailable: {SizeFormatter.Format(available)}\n\n" +
                "Free up some space or choose another destination.");
        }
    }
}

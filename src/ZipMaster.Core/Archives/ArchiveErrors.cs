using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Archives;

/// <summary>Translates library exceptions into the user-facing exception types.</summary>
internal static class ArchiveErrors
{
    public static Exception Classify(Exception ex, string archivePath, bool encrypted, bool passwordSupplied)
    {
        if (ex is EntryReadException { InnerException: { } inner })
        {
            ex = inner;
        }

        if (ex is OperationCanceledException or ZipMasterException)
        {
            return ex;
        }

        if (ex is IOException io && IoErrors.IsLocked(io))
        {
            return new ZipMasterException(
                $"\"{Path.GetFileName(archivePath)}\" is open in another program and cannot be read. Close the program and try again.", ex);
        }

        if (ex is UnauthorizedAccessException)
        {
            return new ZipMasterException($"Access to \"{Path.GetFileName(archivePath)}\" was denied.", ex);
        }

        if (LooksLikePasswordProblem(ex) || encrypted)
        {
            return passwordSupplied
                ? new WrongPasswordException(archivePath, ex)
                : new PasswordRequiredException(archivePath);
        }

        if (LooksUnsupported(ex))
        {
            return new UnsupportedArchiveException(
                $"\"{Path.GetFileName(archivePath)}\" uses a format feature or compression method that ZIPMASTER does not support.\n\nDetails: {ex.Message}", ex);
        }

        var detail = ex is EndOfStreamException
            ? "The archive ends unexpectedly (it is incomplete or truncated)."
            : ex.Message;
        return new CorruptArchiveException(archivePath, detail, ex);
    }

    public static bool LooksLikePasswordProblem(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            var typeName = current.GetType().Name;
            var message = current.Message ?? string.Empty;
            if (typeName.Contains("Crypt", StringComparison.OrdinalIgnoreCase) ||
                typeName.Contains("Password", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("password", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("encrypted", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("decrypt", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool LooksUnsupported(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is NotSupportedException or NotImplementedException)
            {
                return true;
            }

            var message = current.Message ?? string.Empty;
            if (message.Contains("not supported", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("unsupported", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("unknown compression", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("Cannot determine compressed stream type", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}

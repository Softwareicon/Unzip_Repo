using System.Text;
using ICSharpCode.SharpZipLib.Zip;
using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Archives;

/// <summary>Shared helpers for writing ZIP entries with SharpZipLib.</summary>
internal static class ZipWriterHelper
{
    public static ZipOutputStream CreateOutput(Stream destination, CompressionLevelOption level)
    {
        var zip = new ZipOutputStream(destination, StreamCopy.BufferSize)
        {
            IsStreamOwner = false,
            UseZip64 = UseZip64.Dynamic,

            // ZipCrypto keys are made from the password bytes. Fix them to UTF-8 so a password with
            // non-ASCII characters (ä, é, ñ, हिंदी...) gives the same bytes on every PC, whatever its
            // regional settings. ZipCryptoPassword reads such archives back with the same bytes.
            ZipCryptoEncoding = Encoding.UTF8,
        };
        zip.SetLevel(level.ToDeflateLevel());
        return zip;
    }

    /// <summary>
    /// Disposes a writer whose archive is being thrown away (cancelled or failed). Disposing a
    /// <see cref="ZipOutputStream"/> in the middle of an entry makes SharpZipLib throw a "size was ...,
    /// but ... was expected" <see cref="ZipException"/>, which would hide the real reason, such as
    /// <see cref="OperationCanceledException"/> when the user pressed Cancel. The temporary archive is
    /// deleted by the caller.
    /// </summary>
    public static void Abandon(ZipOutputStream zip)
    {
        try
        {
            zip.Dispose();
        }
        catch (Exception ex) when (ex is ZipException or IOException or ObjectDisposedException or InvalidOperationException)
        {
            // The archive is discarded; the original exception is the one that matters.
        }
    }

    public static void WriteDirectory(ZipOutputStream zip, string entryName, DateTime modified)
    {
        // Folder entries are never encrypted (they hold no data; names in ZIP are always visible).
        var savedPassword = zip.Password;
        zip.Password = null;
        try
        {
            var name = entryName.TrimEnd('/') + "/";
            var entry = new ZipEntry(name)
            {
                DateTime = NormalizeTime(modified),
                IsUnicodeText = true,
                CompressionMethod = CompressionMethod.Stored,
                Size = 0,
            };
            zip.PutNextEntry(entry);
            zip.CloseEntry();
        }
        finally
        {
            zip.Password = savedPassword;
        }
    }

    /// <summary>Writes one file entry. Returns the compressed size of the entry.</summary>
    public static long WriteFile(
        ZipOutputStream zip,
        string entryName,
        Stream data,
        long size,
        DateTime modified,
        bool store,
        string? password,
        ZipEncryptionMethod encryption,
        ProgressTracker? tracker,
        CancellationToken ct,
        Crc32? crcCheck = null)
    {
        var entry = new ZipEntry(entryName)
        {
            DateTime = NormalizeTime(modified),
            IsUnicodeText = true,
            CompressionMethod = store ? CompressionMethod.Stored : CompressionMethod.Deflated,
        };

        if (size >= 0)
        {
            entry.Size = size;
        }

        var encrypt = !string.IsNullOrEmpty(password);
        zip.Password = encrypt ? password : null;
        if (encrypt && encryption == ZipEncryptionMethod.Aes256)
        {
            entry.AESKeySize = 256;
        }

        zip.PutNextEntry(entry);
        StreamCopy.Copy(data, zip, tracker, ct, crcCheck);
        zip.CloseEntry();
        return entry.CompressedSize;
    }

    /// <summary>ZIP (DOS) timestamps cannot represent dates before 1980.</summary>
    public static DateTime NormalizeTime(DateTime time)
    {
        if (time.Year < 1980)
        {
            return new DateTime(1980, 1, 1, 0, 0, 0, DateTimeKind.Local);
        }

        return time.Year > 2107 ? new DateTime(2107, 12, 31, 23, 59, 58, DateTimeKind.Local) : time;
    }

    /// <summary>Opens a source file for reading while allowing other programs to keep it open.</summary>
    public static FileStream OpenSource(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, StreamCopy.BufferSize, FileOptions.SequentialScan);
}

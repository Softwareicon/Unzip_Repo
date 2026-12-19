using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Compressors.BZip2;
using SharpCompress.Compressors.Xz;
using SharpCompress.Readers;
using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;
using ScCompressionMode = SharpCompress.Compressors.CompressionMode;

namespace ZipMaster.Core.Archives;

/// <summary>
/// Uniform read access to every supported archive format. All reading goes through SharpCompress
/// (plus System.IO.Compression for plain .gz files).
/// </summary>
internal abstract class ArchiveSource : IDisposable
{
    protected ArchiveSource(string archivePath, string? password)
    {
        ArchivePath = archivePath;
        Password = string.IsNullOrEmpty(password) ? null : password;
        ArchiveLength = new FileInfo(archivePath).Length;
    }

    public string ArchivePath { get; }
    public string? Password { get; }
    public long ArchiveLength { get; }
    public abstract ArchiveFormat Format { get; }
    public abstract bool IsSolid { get; }

    /// <summary>True when the entry list (with sizes and encryption flags) is available without decompressing.</summary>
    public abstract bool KnowsEntriesUpFront { get; }

    /// <summary>Returns how many bytes of the archive file have been consumed (streamed formats only).</summary>
    public virtual Func<long>? PositionProvider => null;

    public abstract IReadOnlyList<ArchiveEntryInfo> GetEntries(CancellationToken ct);

    /// <summary>
    /// Visits entries in archive order. <paramref name="handler"/> receives the entry and a function that
    /// opens its (decompressed, decrypted) data. Entries rejected by <paramref name="selector"/> are skipped.
    /// </summary>
    public abstract void ProcessEntries(Func<ArchiveEntryInfo, bool> selector, Action<ArchiveEntryInfo, Func<Stream>> handler,
        CancellationToken ct);

    public virtual void Dispose()
    {
    }

    public static ArchiveSource Open(string archivePath, string? password)
    {
        if (!File.Exists(archivePath))
        {
            throw new ZipMasterException($"The archive \"{archivePath}\" was not found.");
        }

        var format = ArchiveFormatInfo.Detect(archivePath);
        try
        {
            return ArchiveFormatInfo.IsCompressedStream(format)
                ? new StreamArchiveSource(archivePath, password, format)
                : new RandomAccessArchiveSource(archivePath, password);
        }
        catch (Exception ex) when (ex is not ZipMasterException and not OperationCanceledException)
        {
            if (format == ArchiveFormat.Unknown)
            {
                throw new UnsupportedArchiveException(
                    $"\"{Path.GetFileName(archivePath)}\" is not a supported archive. ZIPMASTER can open ZIP, RAR, 7Z, TAR, GZ, BZ2 and XZ files.", ex);
            }

            throw ArchiveErrors.Classify(ex, archivePath, encrypted: false, passwordSupplied: !string.IsNullOrEmpty(password));
        }
    }

    /// <summary>Opens entry data; failures are reported as <see cref="EntryReadException"/>.</summary>
    protected static Stream OpenGuarded(Func<Stream> open)
    {
        try
        {
            return new GuardedReadStream(open());
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not EntryReadException)
        {
            throw new EntryReadException(ex);
        }
    }

    internal static ArchiveEntryInfo Map(IEntry entry, string? fallbackName = null)
    {
        var key = string.IsNullOrEmpty(entry.Key) ? fallbackName ?? string.Empty : entry.Key;
        var normalized = PathSafety.NormalizeEntryPath(key);
        var isDirectory = entry.IsDirectory || key.EndsWith('/') || key.EndsWith('\\');
        return new ArchiveEntryInfo
        {
            Path = normalized,
            RawKey = key,
            IsDirectory = isDirectory,
            Size = isDirectory ? 0 : entry.Size,
            CompressedSize = isDirectory ? 0 : entry.CompressedSize,
            Modified = SafeDate(entry.LastModifiedTime),
            IsEncrypted = entry.IsEncrypted,
            // Encrypted RAR 5 entries store an HMAC-converted checksum, not the plain CRC-32 of the data,
            // so it cannot be compared (SharpCompress skips this check too). Wrong passwords are still
            // detected by RAR's own password check value.
            Crc = isDirectory || (entry is SharpCompress.Common.Rar.RarEntry && entry.IsEncrypted) ? 0 : SafeCrc(entry),
            CompressionMethod = SafeCompressionName(entry),
            LinkTarget = string.IsNullOrEmpty(entry.LinkTarget) ? null : entry.LinkTarget,
        };
    }

    /// <summary>
    /// CRC-32 of the entry, or 0 when the archive does not store one. RAR 5 directories, and files
    /// saved with a BLAKE2 checksum instead of CRC-32, have no CRC: SharpCompress then throws from
    /// <see cref="IEntry.Crc"/>. 0 means "not available", so the CRC check is skipped for that entry.
    /// </summary>
    private static long SafeCrc(IEntry entry)
    {
        try
        {
            return entry.Crc;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NullReferenceException)
        {
            return 0;
        }
    }

    /// <summary>
    /// Name of the compression method. SharpCompress throws NotImplementedException for 7z folders
    /// whose first coder is AES (encrypted 7z), so that case is reported as "Encrypted" instead.
    /// </summary>
    private static string SafeCompressionName(IEntry entry)
    {
        try
        {
            return entry.CompressionType.ToString();
        }
        catch (Exception ex) when (ex is NotImplementedException or NotSupportedException or InvalidOperationException)
        {
            return entry.IsEncrypted ? "Encrypted" : "Unknown";
        }
    }

    private static DateTime? SafeDate(DateTime? value)
    {
        if (value is not { } date)
        {
            return null;
        }

        return date.Year is < 1601 or > 9000 ? null : date;
    }
}

/// <summary>ZIP, RAR, 7Z and plain TAR: the table of contents can be read directly.</summary>
internal sealed class RandomAccessArchiveSource : ArchiveSource
{
    private readonly IArchive _archive;
    private IReadOnlyList<ArchiveEntryInfo>? _entries;
    private ZipCryptoPassword? _zipCrypto;
    private bool _zipCryptoChecked;

    public RandomAccessArchiveSource(string archivePath, string? password) : base(archivePath, password)
    {
        _archive = ArchiveFactory.Open(archivePath, new ReaderOptions
        {
            Password = Password,
            LookForHeader = false,
            LeaveStreamOpen = false,
        });

        Format = _archive.Type switch
        {
            ArchiveType.Zip => ArchiveFormat.Zip,
            ArchiveType.Rar => ArchiveFormat.Rar,
            ArchiveType.SevenZip => ArchiveFormat.SevenZip,
            ArchiveType.Tar => ArchiveFormat.Tar,
            ArchiveType.GZip => ArchiveFormat.GZip,
            _ => ArchiveFormat.Unknown,
        };
    }

    public override ArchiveFormat Format { get; }
    public override bool IsSolid => _archive.IsSolid;
    public override bool KnowsEntriesUpFront => true;

    public override IReadOnlyList<ArchiveEntryInfo> GetEntries(CancellationToken ct)
    {
        if (_entries is not null)
        {
            return _entries;
        }

        var list = new List<ArchiveEntryInfo>();
        try
        {
            foreach (var entry in _archive.Entries)
            {
                ct.ThrowIfCancellationRequested();
                var info = Map(entry);
                if (info.Path.Length > 0)
                {
                    list.Add(info);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not ZipMasterException)
        {
            throw ArchiveErrors.Classify(ex, ArchivePath, encrypted: false, passwordSupplied: Password is not null);
        }

        _entries = list;
        return list;
    }

    public override void ProcessEntries(Func<ArchiveEntryInfo, bool> selector, Action<ArchiveEntryInfo, Func<Stream>> handler,
        CancellationToken ct)
    {
        // Solid archives (7z, solid RAR) must be decompressed sequentially; opening entries one by one
        // would decompress the archive again for every file.
        if (_archive.IsSolid || _archive.Type == ArchiveType.SevenZip)
        {
            using var reader = _archive.ExtractAllEntries();
            while (reader.MoveToNextEntry())
            {
                ct.ThrowIfCancellationRequested();
                var info = Map(reader.Entry);
                if (info.Path.Length == 0 || !selector(info))
                {
                    continue;
                }

                handler(info, () => OpenGuarded(reader.OpenEntryStream));
            }

            return;
        }

        var zipCrypto = GetZipCryptoReader();
        var index = -1;
        foreach (var entry in _archive.Entries)
        {
            index++;
            ct.ThrowIfCancellationRequested();
            var info = Map(entry);
            if (info.Path.Length == 0 || !selector(info))
            {
                continue;
            }

            var current = entry;
            var currentIndex = index;
            handler(info, zipCrypto is not null && zipCrypto.Handles(currentIndex)
                ? () => OpenGuarded(() => zipCrypto.OpenEntry(currentIndex))
                : () => OpenGuarded(current.OpenEntryStream));
        }
    }

    /// <summary>ZIP with ZipCrypto entries and a non-ASCII password: see <see cref="ZipCryptoPassword"/>.</summary>
    private ZipCryptoPassword? GetZipCryptoReader()
    {
        if (!_zipCryptoChecked)
        {
            _zipCryptoChecked = true;
            if (_archive.Type == ArchiveType.Zip)
            {
                _zipCrypto = ZipCryptoPassword.TryCreate(ArchivePath, Password, _archive.Entries.Count());
            }
        }

        return _zipCrypto;
    }

    public override void Dispose()
    {
        _zipCrypto?.Dispose();
        _archive.Dispose();
    }
}

/// <summary>
/// TAR.GZ / TAR.BZ2 / TAR.XZ (read with a forward-only reader) and single compressed files
/// such as "data.csv.gz" (one entry).
/// </summary>
internal sealed class StreamArchiveSource : ArchiveSource
{
    private readonly ArchiveFormat _compression;
    private readonly bool _containsTar;
    private PositionTrackingStream? _currentStream;

    public StreamArchiveSource(string archivePath, string? password, ArchiveFormat detected) : base(archivePath, password)
    {
        _compression = detected switch
        {
            ArchiveFormat.TarGz or ArchiveFormat.GZip => ArchiveFormat.GZip,
            ArchiveFormat.TarBz2 or ArchiveFormat.BZip2 => ArchiveFormat.BZip2,
            _ => ArchiveFormat.Xz,
        };

        _containsTar = ProbeForTar();
        Format = (_compression, _containsTar) switch
        {
            (ArchiveFormat.GZip, true) => ArchiveFormat.TarGz,
            (ArchiveFormat.BZip2, true) => ArchiveFormat.TarBz2,
            (ArchiveFormat.Xz, true) => ArchiveFormat.TarXz,
            _ => _compression,
        };
    }

    public override ArchiveFormat Format { get; }
    public override bool IsSolid => true;
    public override bool KnowsEntriesUpFront => false;
    public override Func<long>? PositionProvider => () => _currentStream?.BytesRead ?? 0;

    private string SingleEntryName
    {
        get
        {
            var name = Path.GetFileName(ArchivePath);
            var stem = Path.GetFileNameWithoutExtension(name);
            return string.IsNullOrWhiteSpace(stem) ? name + ".out" : stem;
        }
    }

    public override IReadOnlyList<ArchiveEntryInfo> GetEntries(CancellationToken ct)
    {
        var list = new List<ArchiveEntryInfo>();
        ProcessEntries(_ => true, (info, _) => list.Add(info), ct, readData: false);
        return list;
    }

    public override void ProcessEntries(Func<ArchiveEntryInfo, bool> selector, Action<ArchiveEntryInfo, Func<Stream>> handler,
        CancellationToken ct) => ProcessEntries(selector, handler, ct, readData: true);

    private void ProcessEntries(Func<ArchiveEntryInfo, bool> selector, Action<ArchiveEntryInfo, Func<Stream>> handler,
        CancellationToken ct, bool readData)
    {
        using var file = OpenFile();
        _currentStream = file;
        try
        {
            if (_containsTar)
            {
                // The TAR reader runs on our own decompressor (not SharpCompress' auto-detected one) so
                // that the end of the compressed stream can be verified below.
                using var decompressed = OpenDecompressor(file);
                using var reader = OpenTarReader(decompressed);
                while (true)
                {
                    bool moved;
                    try
                    {
                        moved = reader.MoveToNextEntry();
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        throw ArchiveErrors.Classify(ex, ArchivePath, encrypted: false, passwordSupplied: false);
                    }

                    if (!moved)
                    {
                        break;
                    }

                    ct.ThrowIfCancellationRequested();
                    var info = Map(reader.Entry);
                    if (info.Path.Length == 0 || !selector(info))
                    {
                        continue;
                    }

                    handler(info, () => OpenGuarded(reader.OpenEntryStream));
                }

                if (readData)
                {
                    VerifyCompressedEnd(decompressed, ct);
                }

                return;
            }

            var single = new ArchiveEntryInfo
            {
                Path = SingleEntryName,
                RawKey = SingleEntryName,
                Size = -1, // single compressed streams do not reliably store the original size
                CompressedSize = ArchiveLength,
                Modified = File.GetLastWriteTime(ArchivePath),
                CompressionMethod = ArchiveFormatInfo.DisplayName(_compression),
            };

            if (selector(single))
            {
                handler(single, () => readData
                    ? OpenGuarded(() => OpenDecompressor(file))
                    : Stream.Null);
            }
        }
        finally
        {
            _currentStream = null;
        }
    }

    private PositionTrackingStream OpenFile() =>
        new(new FileStream(ArchivePath, FileMode.Open, FileAccess.Read, FileShare.Read, StreamCopy.BufferSize));

    private static IReader OpenTarReader(Stream decompressed) =>
        SharpCompress.Readers.Tar.TarReader.Open(decompressed, new ReaderOptions { LeaveStreamOpen = true, LookForHeader = false });

    /// <summary>
    /// Reads what is left after the last TAR entry (end-of-archive blocks and padding) so the decompressor
    /// reaches the end of the compressed data and checks it. A file cut off after the last complete
    /// entry is otherwise not noticed, because the TAR reader stops early.
    /// </summary>
    private void VerifyCompressedEnd(Stream decompressed, CancellationToken ct)
    {
        try
        {
            var buffer = new byte[StreamCopy.BufferSize];
            while (decompressed.Read(buffer, 0, buffer.Length) > 0)
            {
                ct.ThrowIfCancellationRequested();
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw ArchiveErrors.Classify(ex, ArchivePath, encrypted: false, passwordSupplied: false);
        }
    }

    // GZip: SharpZipLib's GZipInputStream checks the CRC-32 and length stored at the end of the file and
    // reports a truncated file. System.IO.Compression.GZipStream silently returns the partial data.
    // It also reads multi-member files (several .gz streams joined together).
    private Stream OpenDecompressor(Stream stream) => _compression switch
    {
        ArchiveFormat.GZip => new ICSharpCode.SharpZipLib.GZip.GZipInputStream(stream) { IsStreamOwner = false },
        ArchiveFormat.BZip2 => new BZip2Stream(stream, ScCompressionMode.Decompress, true),
        _ => new XZStream(stream),
    };

    /// <summary>Checks whether the compressed stream contains a TAR archive.</summary>
    private bool ProbeForTar()
    {
        using var file = OpenFile();
        try
        {
            using var decompressed = OpenDecompressor(file);
            var header = new byte[512];
            var read = decompressed.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
            if (read < 512)
            {
                return false;
            }

            if (header[257] == 'u' && header[258] == 's' && header[259] == 't' && header[260] == 'a' && header[261] == 'r')
            {
                return true;
            }

            // Old-style (v7) TAR headers have no magic; validate the header checksum instead.
            return IsValidTarChecksum(header);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw ArchiveErrors.Classify(ex, ArchivePath, encrypted: false, passwordSupplied: false);
        }
    }

    private static bool IsValidTarChecksum(byte[] header)
    {
        var text = System.Text.Encoding.ASCII.GetString(header, 148, 8).Trim('\0', ' ');
        if (text.Length == 0)
        {
            return false;
        }

        try
        {
            var stored = Convert.ToInt64(text, 8);
            long sum = 0;
            for (var i = 0; i < 512; i++)
            {
                sum += i is >= 148 and < 156 ? 32 : header[i];
            }

            return sum == stored;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

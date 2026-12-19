using System.Globalization;
using System.Text;
using SharpCompress.Archives;
using SharpCompress.Readers;

namespace ZipMaster.Core.Archives;

/// <summary>
/// Reads ZipCrypto ("traditional PKWARE") entries whose password contains non-ASCII characters.
/// </summary>
/// <remarks>
/// SharpCompress turns the password into bytes but then feeds only as many bytes into the ZipCrypto
/// keys as the password has characters. With UTF-8, "ä" is 2 bytes, so the keys come out wrong and
/// the right password is rejected. Here the wanted bytes are passed as a Latin-1 string (one
/// character per byte) together with a Latin-1 password encoding, so SharpCompress uses exactly those
/// bytes. AES entries are not affected and keep using the normal password.
/// <para>
/// Byte forms tried, in order: UTF-8 (what ZIPMASTER writes, see <see cref="ZipWriterHelper.CreateOutput"/>),
/// then the PC's OEM and ANSI code pages, which Windows Explorer and older tools use.
/// </para>
/// </remarks>
internal sealed class ZipCryptoPassword : IDisposable
{
    private readonly string _archivePath;
    private readonly HashSet<int> _zipCryptoEntries;
    private readonly IReadOnlyList<ReaderOptions> _candidates;
    private readonly IArchive?[] _archives;
    private readonly IReadOnlyList<IArchiveEntry>?[] _entries;

    private ZipCryptoPassword(string archivePath, HashSet<int> zipCryptoEntries, IReadOnlyList<ReaderOptions> candidates)
    {
        _archivePath = archivePath;
        _zipCryptoEntries = zipCryptoEntries;
        _candidates = candidates;
        _archives = new IArchive?[candidates.Count];
        _entries = new IReadOnlyList<IArchiveEntry>?[candidates.Count];
    }

    /// <summary>
    /// Returns a reader for the ZipCrypto entries of a ZIP archive, or null when it is not needed: the
    /// password is plain ASCII, no entry uses ZipCrypto, or the archive cannot be inspected.
    /// </summary>
    public static ZipCryptoPassword? TryCreate(string archivePath, string? password, int entryCount)
    {
        if (string.IsNullOrEmpty(password) || password.All(c => c <= 0x7F))
        {
            return null;
        }

        var zipCrypto = FindZipCryptoEntries(archivePath, entryCount);
        if (zipCrypto is null || zipCrypto.Count == 0)
        {
            return null;
        }

        var candidates = CandidateOptions(password);
        return candidates.Count == 0 ? null : new ZipCryptoPassword(archivePath, zipCrypto, candidates);
    }

    public bool Handles(int index) => _zipCryptoEntries.Contains(index);

    /// <summary>Opens entry <paramref name="index"/> (central-directory order) with each password form in turn.</summary>
    public Stream OpenEntry(int index)
    {
        Exception? last = null;
        for (var i = 0; i < _candidates.Count; i++)
        {
            _archives[i] ??= ArchiveFactory.Open(_archivePath, _candidates[i]);
            _entries[i] ??= _archives[i]!.Entries.ToList();
            try
            {
                return _entries[i]![index].OpenEntryStream();
            }
            catch (SharpCompress.Common.CryptographicException ex)
            {
                last = ex;
            }
        }

        throw last ?? new SharpCompress.Common.CryptographicException("The password did not match.");
    }

    public void Dispose()
    {
        foreach (var archive in _archives)
        {
            archive?.Dispose();
        }
    }

    /// <summary>
    /// Central-directory indexes of entries encrypted with ZipCrypto (not AES), or null when SharpZipLib
    /// cannot read the archive or sees a different number of entries than SharpCompress.
    /// </summary>
    private static HashSet<int>? FindZipCryptoEntries(string archivePath, int expectedCount)
    {
        try
        {
            using var zip = new ICSharpCode.SharpZipLib.Zip.ZipFile(archivePath);
            if (zip.Count != expectedCount)
            {
                return null;
            }

            var result = new HashSet<int>();
            for (var i = 0; i < (int)zip.Count; i++)
            {
                var entry = zip[i];
                if (entry.IsCrypted && entry.AESKeySize == 0)
                {
                    result.Add(i);
                }
            }

            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>The password in each byte form worth trying, as reader options for SharpCompress.</summary>
    internal static IReadOnlyList<ReaderOptions> CandidateOptions(string password)
    {
        var forms = new List<byte[]>();
        void TryAdd(Func<string, byte[]> encode)
        {
            byte[] bytes;
            try
            {
                bytes = encode(password);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
            {
                // The password cannot be written in this code page; skip it rather than guess.
                return;
            }

            if (!forms.Any(f => f.AsSpan().SequenceEqual(bytes)))
            {
                forms.Add(bytes);
            }
        }

        TryAdd(Encoding.UTF8.GetBytes);
        var culture = CultureInfo.CurrentCulture.TextInfo;
        foreach (var codePage in new[] { culture.OEMCodePage, culture.ANSICodePage, 437 })
        {
            var encoding = StrictCodePage(codePage);
            if (encoding is not null)
            {
                TryAdd(encoding.GetBytes);
            }
        }

        return forms.Select(bytes =>
        {
            var options = new ReaderOptions
            {
                Password = Encoding.Latin1.GetString(bytes),
                LookForHeader = false,
                LeaveStreamOpen = false,
            };
            options.ArchiveEncoding.Password = Encoding.Latin1;
            return options;
        }).ToList();
    }

    /// <summary>A code page that throws instead of writing "?" for characters it cannot represent.</summary>
    private static Encoding? StrictCodePage(int codePage)
    {
        if (codePage is <= 0 or 65001)
        {
            return null;
        }

        try
        {
            // Not registered globally: that would change the default encoding other code relies on.
            return CodePagesEncodingProvider.Instance.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)
                ?? Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}

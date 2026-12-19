namespace ZipMaster.Core.Models;

/// <summary>Detects archive formats from file names and file signatures ("magic bytes").</summary>
public static class ArchiveFormatInfo
{
    /// <summary>Extensions recognised as archives (lower case, with leading dot).</summary>
    public static readonly IReadOnlyList<string> SupportedExtensions = new[]
    {
        ".zip", ".zipx", ".rar", ".7z", ".tar", ".tgz", ".tbz", ".tbz2", ".txz",
        ".gz", ".gzip", ".bz2", ".xz",
    };

    /// <summary>Filter string for open-file dialogs.</summary>
    public const string OpenDialogFilter =
        "All supported archives|*.zip;*.zipx;*.rar;*.7z;*.tar;*.tgz;*.tbz;*.tbz2;*.txz;*.gz;*.gzip;*.bz2;*.xz|" +
        "ZIP archives (*.zip)|*.zip;*.zipx|RAR archives (*.rar)|*.rar|7-Zip archives (*.7z)|*.7z|" +
        "TAR archives (*.tar, *.tar.gz, *.tgz)|*.tar;*.tgz;*.gz;*.tbz;*.tbz2;*.bz2;*.txz;*.xz|All files (*.*)|*.*";

    public static bool HasArchiveExtension(string path)
    {
        var lower = path.ToLowerInvariant();
        return SupportedExtensions.Any(lower.EndsWith);
    }

    /// <summary>Detects the format using the file signature first and the extension second.</summary>
    public static ArchiveFormat Detect(string path)
    {
        var byExtension = DetectFromExtension(path);
        ArchiveFormat bySignature;
        try
        {
            bySignature = DetectFromSignature(path);
        }
        catch (IOException)
        {
            return byExtension;
        }
        catch (UnauthorizedAccessException)
        {
            return byExtension;
        }

        if (bySignature == ArchiveFormat.Unknown)
        {
            return byExtension;
        }

        // The signature only says "gzip"/"bzip2"/"xz"; the extension tells us if a TAR is inside.
        return bySignature switch
        {
            ArchiveFormat.GZip when byExtension is ArchiveFormat.TarGz => ArchiveFormat.TarGz,
            ArchiveFormat.BZip2 when byExtension is ArchiveFormat.TarBz2 => ArchiveFormat.TarBz2,
            ArchiveFormat.Xz when byExtension is ArchiveFormat.TarXz => ArchiveFormat.TarXz,
            _ => bySignature,
        };
    }

    public static ArchiveFormat DetectFromExtension(string path)
    {
        var name = Path.GetFileName(path).ToLowerInvariant();
        if (name.EndsWith(".tar.gz") || name.EndsWith(".tgz"))
        {
            return ArchiveFormat.TarGz;
        }

        if (name.EndsWith(".tar.bz2") || name.EndsWith(".tbz") || name.EndsWith(".tbz2"))
        {
            return ArchiveFormat.TarBz2;
        }

        if (name.EndsWith(".tar.xz") || name.EndsWith(".txz"))
        {
            return ArchiveFormat.TarXz;
        }

        return Path.GetExtension(name) switch
        {
            ".zip" or ".zipx" => ArchiveFormat.Zip,
            ".rar" => ArchiveFormat.Rar,
            ".7z" => ArchiveFormat.SevenZip,
            ".tar" => ArchiveFormat.Tar,
            ".gz" or ".gzip" => ArchiveFormat.GZip,
            ".bz2" => ArchiveFormat.BZip2,
            ".xz" => ArchiveFormat.Xz,
            _ => ArchiveFormat.Unknown,
        };
    }

    public static ArchiveFormat DetectFromSignature(string path)
    {
        Span<byte> header = stackalloc byte[512];
        int read;
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            read = fs.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        }

        header = header[..read];
        if (read >= 4 && header[0] == 'P' && header[1] == 'K' &&
            ((header[2] == 3 && header[3] == 4) || (header[2] == 5 && header[3] == 6) || (header[2] == 7 && header[3] == 8)))
        {
            return ArchiveFormat.Zip;
        }

        if (read >= 7 && header[0] == 'R' && header[1] == 'a' && header[2] == 'r' && header[3] == '!' &&
            header[4] == 0x1A && header[5] == 0x07)
        {
            return ArchiveFormat.Rar;
        }

        if (read >= 6 && header[0] == '7' && header[1] == 'z' && header[2] == 0xBC && header[3] == 0xAF &&
            header[4] == 0x27 && header[5] == 0x1C)
        {
            return ArchiveFormat.SevenZip;
        }

        if (read >= 2 && header[0] == 0x1F && header[1] == 0x8B)
        {
            return ArchiveFormat.GZip;
        }

        if (read >= 3 && header[0] == 'B' && header[1] == 'Z' && header[2] == 'h')
        {
            return ArchiveFormat.BZip2;
        }

        if (read >= 6 && header[0] == 0xFD && header[1] == '7' && header[2] == 'z' && header[3] == 'X' &&
            header[4] == 'Z' && header[5] == 0x00)
        {
            return ArchiveFormat.Xz;
        }

        if (read >= 262 && header[257] == 'u' && header[258] == 's' && header[259] == 't' &&
            header[260] == 'a' && header[261] == 'r')
        {
            return ArchiveFormat.Tar;
        }

        return ArchiveFormat.Unknown;
    }

    public static string DisplayName(ArchiveFormat format) => format switch
    {
        ArchiveFormat.Zip => "ZIP",
        ArchiveFormat.Rar => "RAR",
        ArchiveFormat.SevenZip => "7-Zip",
        ArchiveFormat.Tar => "TAR",
        ArchiveFormat.TarGz => "TAR.GZ",
        ArchiveFormat.TarBz2 => "TAR.BZ2",
        ArchiveFormat.TarXz => "TAR.XZ",
        ArchiveFormat.GZip => "GZIP",
        ArchiveFormat.BZip2 => "BZIP2",
        ArchiveFormat.Xz => "XZ",
        _ => "Unknown",
    };

    /// <summary>File extension used when ZIPMASTER creates an archive of this format.</summary>
    public static string CreationExtension(ArchiveFormat format) => format switch
    {
        ArchiveFormat.Zip => ".zip",
        ArchiveFormat.Tar => ".tar",
        ArchiveFormat.TarGz => ".tar.gz",
        _ => throw new NotSupportedException($"ZIPMASTER cannot create {DisplayName(format)} archives."),
    };

    /// <summary>Formats ZIPMASTER can create.</summary>
    public static readonly IReadOnlyList<ArchiveFormat> CreatableFormats = new[]
    {
        ArchiveFormat.Zip, ArchiveFormat.TarGz, ArchiveFormat.Tar,
    };

    /// <summary>Returns the archive's file name without any archive extension ("report.tar.gz" → "report").</summary>
    public static string NameWithoutArchiveExtension(string path)
    {
        var name = Path.GetFileName(path);
        var lower = name.ToLowerInvariant();
        foreach (var ext in new[] { ".tar.gz", ".tar.bz2", ".tar.xz" })
        {
            if (lower.EndsWith(ext) && name.Length > ext.Length)
            {
                return name[..^ext.Length];
            }
        }

        var withoutExt = Path.GetFileNameWithoutExtension(name);
        return string.IsNullOrWhiteSpace(withoutExt) ? name : withoutExt;
    }

    /// <summary>True for formats that compress a single stream (TAR or a single file inside).</summary>
    internal static bool IsCompressedStream(ArchiveFormat format) =>
        format is ArchiveFormat.TarGz or ArchiveFormat.TarBz2 or ArchiveFormat.TarXz
            or ArchiveFormat.GZip or ArchiveFormat.BZip2 or ArchiveFormat.Xz;
}

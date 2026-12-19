namespace ZipMaster.Core.Services;

public enum Compressibility
{
    High,
    Medium,
    Low,
}

/// <summary>Explains how well a file type is expected to compress.</summary>
public sealed record CompressibilityInfo(Compressibility Level, string Category, string Explanation)
{
    public bool AlreadyCompressed => Level == Compressibility.Low;

    public string LevelText => Level switch
    {
        Compressibility.High => "High",
        Compressibility.Medium => "Medium",
        _ => "Low",
    };
}

/// <summary>
/// Knows which file types are already compressed internally (JPG, MP4, DOCX...) so the user can be told
/// up front that ZIP will package them safely but will not make them much smaller.
/// </summary>
public static class CompressibilityAdvisor
{
    private static readonly Dictionary<string, (Compressibility Level, string Category)> Known =
        new(StringComparer.OrdinalIgnoreCase)
        {
            // Text and data — compress very well.
            [".txt"] = (Compressibility.High, "Text"),
            [".csv"] = (Compressibility.High, "Data"),
            [".tsv"] = (Compressibility.High, "Data"),
            [".log"] = (Compressibility.High, "Text"),
            [".xml"] = (Compressibility.High, "Data"),
            [".json"] = (Compressibility.High, "Data"),
            [".html"] = (Compressibility.High, "Web page"),
            [".htm"] = (Compressibility.High, "Web page"),
            [".css"] = (Compressibility.High, "Code"),
            [".js"] = (Compressibility.High, "Code"),
            [".cs"] = (Compressibility.High, "Code"),
            [".py"] = (Compressibility.High, "Code"),
            [".sql"] = (Compressibility.High, "Data"),
            [".md"] = (Compressibility.High, "Text"),
            [".rtf"] = (Compressibility.High, "Document"),
            [".ini"] = (Compressibility.High, "Settings"),
            [".bmp"] = (Compressibility.High, "Image (uncompressed)"),
            [".wav"] = (Compressibility.Medium, "Audio (uncompressed)"),
            [".tif"] = (Compressibility.Medium, "Image"),
            [".tiff"] = (Compressibility.Medium, "Image"),
            [".svg"] = (Compressibility.High, "Vector image"),
            // Legacy binary Office formats are not compressed internally.
            [".doc"] = (Compressibility.High, "Word document"),
            [".xls"] = (Compressibility.High, "Excel workbook"),
            [".ppt"] = (Compressibility.Medium, "PowerPoint presentation"),
            [".mdb"] = (Compressibility.High, "Database"),
            [".accdb"] = (Compressibility.High, "Database"),
            // Programs compress moderately.
            [".exe"] = (Compressibility.Medium, "Program"),
            [".dll"] = (Compressibility.Medium, "Program library"),
            [".msi"] = (Compressibility.Low, "Installer"),
            [".iso"] = (Compressibility.Medium, "Disc image"),
            [".psd"] = (Compressibility.Medium, "Photoshop image"),
            [".pdf"] = (Compressibility.Low, "PDF document"),
            // Already compressed internally.
            [".docx"] = (Compressibility.Low, "Word document"),
            [".xlsx"] = (Compressibility.Low, "Excel workbook"),
            [".pptx"] = (Compressibility.Low, "PowerPoint presentation"),
            [".odt"] = (Compressibility.Low, "Document"),
            [".ods"] = (Compressibility.Low, "Spreadsheet"),
            [".odp"] = (Compressibility.Low, "Presentation"),
            [".epub"] = (Compressibility.Low, "E-book"),
            [".jpg"] = (Compressibility.Low, "JPEG image"),
            [".jpeg"] = (Compressibility.Low, "JPEG image"),
            [".png"] = (Compressibility.Low, "PNG image"),
            [".gif"] = (Compressibility.Low, "GIF image"),
            [".webp"] = (Compressibility.Low, "WebP image"),
            [".heic"] = (Compressibility.Low, "HEIC image"),
            [".avif"] = (Compressibility.Low, "AVIF image"),
            [".mp4"] = (Compressibility.Low, "Video"),
            [".mkv"] = (Compressibility.Low, "Video"),
            [".mov"] = (Compressibility.Low, "Video"),
            [".avi"] = (Compressibility.Low, "Video"),
            [".wmv"] = (Compressibility.Low, "Video"),
            [".webm"] = (Compressibility.Low, "Video"),
            [".mp3"] = (Compressibility.Low, "Audio"),
            [".aac"] = (Compressibility.Low, "Audio"),
            [".m4a"] = (Compressibility.Low, "Audio"),
            [".ogg"] = (Compressibility.Low, "Audio"),
            [".opus"] = (Compressibility.Low, "Audio"),
            [".flac"] = (Compressibility.Low, "Audio (lossless, compressed)"),
            [".wma"] = (Compressibility.Low, "Audio"),
            [".zip"] = (Compressibility.Low, "Archive"),
            [".rar"] = (Compressibility.Low, "Archive"),
            [".7z"] = (Compressibility.Low, "Archive"),
            [".gz"] = (Compressibility.Low, "Archive"),
            [".tgz"] = (Compressibility.Low, "Archive"),
            [".bz2"] = (Compressibility.Low, "Archive"),
            [".xz"] = (Compressibility.Low, "Archive"),
            [".cab"] = (Compressibility.Low, "Archive"),
            [".jar"] = (Compressibility.Low, "Java archive"),
            [".apk"] = (Compressibility.Low, "Android package"),
        };

    public static CompressibilityInfo Analyze(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        if (!Known.TryGetValue(extension, out var info))
        {
            var label = string.IsNullOrEmpty(extension) ? "File" : extension.TrimStart('.').ToUpperInvariant() + " file";
            return new CompressibilityInfo(Compressibility.Medium, label,
                "Compression depends on the content of this file.");
        }

        var typeName = extension.TrimStart('.').ToUpperInvariant();
        var explanation = info.Level switch
        {
            Compressibility.High => $"{typeName} files usually compress very well (often 50–90% smaller).",
            Compressibility.Medium => $"{typeName} files usually compress moderately (often 10–50% smaller).",
            _ => $"{typeName} files are already compressed internally. ZIP will package them safely without changing them, but the archive will be only slightly smaller (typically 0–5%).",
        };

        return new CompressibilityInfo(info.Level, info.Category, explanation);
    }

    /// <summary>A summary message for a set of files, or null when no special explanation is needed.</summary>
    public static string? SummaryFor(IEnumerable<string> fileNames)
    {
        var names = fileNames.ToList();
        if (names.Count == 0)
        {
            return null;
        }

        var low = names.Count(n => Analyze(n).AlreadyCompressed);
        if (low == 0)
        {
            return null;
        }

        if (low == names.Count)
        {
            return "All selected files are already compressed (for example JPG, PNG, MP4, MP3, DOCX, XLSX, PPTX or PDF). " +
                   "ZIPMASTER will package them into one archive without changing them, but expect only a small size reduction.";
        }

        return $"{low} of {names.Count} files are already compressed (for example JPG, MP4 or DOCX). " +
               "They will be packaged safely but will not become much smaller. The other files should compress normally.";
    }
}

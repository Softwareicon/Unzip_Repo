using SysCompressionLevel = System.IO.Compression.CompressionLevel;

namespace ZipMaster.Core.Models;

public static class CompressionLevelExtensions
{
    /// <summary>Deflate level (0-9) used for ZIP archives.</summary>
    public static int ToDeflateLevel(this CompressionLevelOption level) => level switch
    {
        CompressionLevelOption.Store => 0,
        CompressionLevelOption.Fastest => 1,
        CompressionLevelOption.Fast => 3,
        CompressionLevelOption.Normal => 6,
        CompressionLevelOption.Maximum => 9,
        _ => 6,
    };

    /// <summary>Closest System.IO.Compression level (used for .tar.gz archives).</summary>
    public static SysCompressionLevel ToSystemLevel(this CompressionLevelOption level) => level switch
    {
        CompressionLevelOption.Store => SysCompressionLevel.NoCompression,
        CompressionLevelOption.Fastest => SysCompressionLevel.Fastest,
        CompressionLevelOption.Fast => SysCompressionLevel.Fastest,
        CompressionLevelOption.Normal => SysCompressionLevel.Optimal,
        CompressionLevelOption.Maximum => SysCompressionLevel.SmallestSize,
        _ => SysCompressionLevel.Optimal,
    };

    public static string DisplayName(this CompressionLevelOption level) => level switch
    {
        CompressionLevelOption.Store => "Store (no compression)",
        CompressionLevelOption.Fastest => "Fastest",
        CompressionLevelOption.Fast => "Fast",
        CompressionLevelOption.Normal => "Normal",
        CompressionLevelOption.Maximum => "Maximum",
        _ => level.ToString(),
    };

    public static string Description(this CompressionLevelOption level) => level switch
    {
        CompressionLevelOption.Store => "Packages files without compressing them. Quickest; archive is about the same size as the files.",
        CompressionLevelOption.Fastest => "Very quick with light compression. Good for large files you need to package fast.",
        CompressionLevelOption.Fast => "Quick with good compression.",
        CompressionLevelOption.Normal => "Balanced speed and size. Recommended for most files.",
        CompressionLevelOption.Maximum => "Smallest archive, slowest. Best for text, documents and data files.",
        _ => string.Empty,
    };
}

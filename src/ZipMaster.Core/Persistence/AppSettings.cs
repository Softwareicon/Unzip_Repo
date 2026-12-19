using ZipMaster.Core.Models;

namespace ZipMaster.Core.Persistence;

/// <summary>User preferences, saved as JSON in %AppData%\ZIPMASTER\settings.json.</summary>
public sealed class AppSettings
{
    /// <summary>Default extraction folder. Empty = the folder that contains the archive.</summary>
    public string DefaultExtractLocation { get; set; } = string.Empty;

    /// <summary>Default folder for new archives. Empty = the folder that contains the first selected item.</summary>
    public string DefaultArchiveLocation { get; set; } = string.Empty;

    public CompressionLevelOption DefaultCompressionLevel { get; set; } = CompressionLevelOption.Normal;
    public ArchiveFormat DefaultArchiveFormat { get; set; } = ArchiveFormat.Zip;
    public ZipEncryptionMethod DefaultEncryption { get; set; } = ZipEncryptionMethod.Aes256;
    public OverwriteMode DefaultOverwriteMode { get; set; } = OverwriteMode.Ask;
    public AppTheme Theme { get; set; } = AppTheme.Light;

    /// <summary>Ask before replacing existing files or archives.</summary>
    public bool ConfirmBeforeOverwriting { get; set; } = true;

    public bool OpenDestinationAfterExtraction { get; set; }
    public bool RememberRecentArchives { get; set; } = true;
    public bool ShowSplashScreen { get; set; } = true;
    public bool PreserveFolderStructure { get; set; } = true;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}

using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using ZipMaster.App.Services;
using ZipMaster.Core.Models;
using ZipMaster.Core.Services;
using ZipMaster.Core.Utilities;

namespace ZipMaster.App.ViewModels;

public enum PageKind
{
    Home,
    Create,
    Compress,
    Extract,
    Browser,
    Recent,
    History,
    Settings,
    Help,
    About,
}

/// <summary>Implemented by pages that refresh their data when shown.</summary>
public interface IPageViewModel
{
    void OnNavigatedTo();
}

public sealed record NavItem(PageKind Kind, string Title, string Glyph, bool StartsGroup = false);

/// <summary>An option shown in a ComboBox: the value plus a friendly name and description.</summary>
public sealed record Option<T>(T Value, string Name, string Description = "")
{
    public override string ToString() => Name;
}

public static class Options
{
    public static IReadOnlyList<Option<CompressionLevelOption>> Levels { get; } =
        Enum.GetValues<CompressionLevelOption>()
            .Select(l => new Option<CompressionLevelOption>(l, l.DisplayName(), l.Description()))
            .ToList();

    public static IReadOnlyList<Option<ArchiveFormat>> CreateFormats { get; } = new[]
    {
        new Option<ArchiveFormat>(ArchiveFormat.Zip, "ZIP (.zip)", "Opens everywhere. Supports passwords (AES-256)."),
        new Option<ArchiveFormat>(ArchiveFormat.TarGz, "TAR.GZ (.tar.gz)", "Common on Linux and macOS. No password support."),
        new Option<ArchiveFormat>(ArchiveFormat.Tar, "TAR (.tar)", "Packages files without compression. No password support."),
    };

    public static IReadOnlyList<Option<ZipEncryptionMethod>> Encryption { get; } = new[]
    {
        new Option<ZipEncryptionMethod>(ZipEncryptionMethod.Aes256, "AES-256 (recommended)",
            "Strong encryption. Opens in ZIPMASTER, 7-Zip, WinRAR and WinZip. Windows Explorer's built-in ZIP viewer cannot open AES archives."),
        new Option<ZipEncryptionMethod>(ZipEncryptionMethod.ZipCrypto, "ZipCrypto (legacy)",
            "Weak, old encryption that opens almost everywhere, including Windows Explorer. Use only for compatibility."),
    };

    public static IReadOnlyList<Option<OverwriteMode>> Overwrite { get; } = new[]
    {
        new Option<OverwriteMode>(OverwriteMode.Ask, "Ask me each time"),
        new Option<OverwriteMode>(OverwriteMode.Overwrite, "Replace existing files"),
        new Option<OverwriteMode>(OverwriteMode.Skip, "Skip existing files"),
        new Option<OverwriteMode>(OverwriteMode.KeepBoth, "Keep both (rename new files)"),
    };

    public static IReadOnlyList<Option<AddMode>> AddModes { get; } = new[]
    {
        new Option<AddMode>(AddMode.AddAndReplace, "Add and replace files", "Adds all files; files with the same name are replaced."),
        new Option<AddMode>(AddMode.UpdateNewerOnly, "Update (newer files only)", "Adds new files and replaces files only when yours are newer."),
    };

    public static IReadOnlyList<Option<AppTheme>> Themes { get; } = new[]
    {
        new Option<AppTheme>(AppTheme.Light, "Light"),
        new Option<AppTheme>(AppTheme.Dark, "Dark"),
        new Option<AppTheme>(AppTheme.System, "Use Windows setting"),
    };
}

/// <summary>A file or folder selected for compression.</summary>
public sealed partial class SourceItemViewModel : ObservableObject
{
    public SourceItemViewModel(string path)
    {
        Path = System.IO.Path.GetFullPath(path);
        IsFolder = Directory.Exists(Path);
        Name = IsFolder ? new DirectoryInfo(Path).Name : System.IO.Path.GetFileName(Path);
        if (string.IsNullOrEmpty(Name))
        {
            Name = Path;
        }

        Location = System.IO.Path.GetDirectoryName(Path) ?? string.Empty;
        TypeName = ShellIconService.GetTypeName(Name, IsFolder);
        var info = IsFolder ? null : CompressibilityAdvisor.Analyze(Name);
        Category = info?.Category ?? "Folder";
        CompressibilityText = info?.LevelText ?? "Mixed";
        Explanation = info?.Explanation ?? "Folders are compressed file by file; results depend on their contents.";
        AlreadyCompressed = info?.AlreadyCompressed ?? false;

        if (!IsFolder)
        {
            try
            {
                Size = new FileInfo(Path).Length;
                SizeText = SizeFormatter.Format(Size);
                FileCount = 1;
            }
            catch (IOException)
            {
                SizeText = "—";
            }
        }
        else
        {
            SizeText = "Calculating…";
        }
    }

    public string Path { get; }
    public string Name { get; }
    public string Location { get; }
    public bool IsFolder { get; }
    public string TypeName { get; }
    public string Category { get; }
    public string CompressibilityText { get; }
    public string Explanation { get; }
    public bool AlreadyCompressed { get; }

    [ObservableProperty] private long _size;
    [ObservableProperty] private string _sizeText = string.Empty;
    [ObservableProperty] private int _fileCount;

    /// <summary>Computes the total size of a folder in the background.</summary>
    public async Task CalculateFolderSizeAsync(CancellationToken ct)
    {
        if (!IsFolder)
        {
            return;
        }

        var (size, count) = await Task.Run(() =>
        {
            long total = 0;
            var files = 0;
            try
            {
                var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 };
                foreach (var file in new DirectoryInfo(Path).EnumerateFiles("*", options))
                {
                    ct.ThrowIfCancellationRequested();
                    total += file.Length;
                    files++;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }

            return (total, files);
        }, ct);

        Size = size;
        FileCount = count;
        SizeText = $"{SizeFormatter.Format(size)} · {count:N0} files";
    }
}

/// <summary>A file or folder shown in the archive browser.</summary>
public sealed class ArchiveItemViewModel
{
    public required string Name { get; init; }
    public required string FullPath { get; init; }
    public bool IsFolder { get; init; }
    public long Size { get; init; }
    public long PackedSize { get; init; }
    public DateTime? Modified { get; init; }
    public bool IsEncrypted { get; init; }
    public int FileCount { get; init; }
    public string Location { get; init; } = string.Empty;

    public string TypeName => ShellIconService.GetTypeName(Name, IsFolder);
    public string SizeText => IsFolder ? $"{FileCount:N0} item(s)" : Size >= 0 ? SizeFormatter.Format(Size) : "—";
    public string PackedText => PackedSize >= 0 ? SizeFormatter.Format(PackedSize) : "—";
    public string ModifiedText => Modified is { } m ? m.ToString("g") : "—";
    public string RatioText => !IsFolder && Size > 0 && PackedSize >= 0 ? $"{Math.Max(0, 100 - PackedSize * 100.0 / Size):0}%" : string.Empty;
    public string DisplayLocation => string.IsNullOrEmpty(Location) ? "\\" : Location.Replace('/', '\\');
}

public sealed record BreadcrumbItem(string Name, string Path);

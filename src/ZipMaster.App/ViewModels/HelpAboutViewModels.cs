using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.Input;
using ZipMaster.App.Services;

namespace ZipMaster.App.ViewModels;

public sealed record HelpTopic(string Glyph, string Title, string Body);
public sealed record ShortcutItem(string Keys, string Action);
public sealed record FormatSupport(string Format, string Open, string Extract, string Create, string Edit, string Password);
public sealed record ComponentInfo(string Name, string Purpose, string License);

public sealed partial class HelpViewModel
{
    public IReadOnlyList<HelpTopic> Topics { get; } = new[]
    {
        new HelpTopic("\uE710", "Create an archive",
            "Open Create Archive, add files or folders (or drag them into the window), choose a name, destination and compression level, then click Create Archive. Original files are only read — they are never changed."),
        new HelpTopic("\uE7B8", "Compress files and see the savings",
            "Compress Files shows how well each file type compresses before you start and reports original size, compressed size, space saved, percentage, ratio and time afterwards. Photos, videos, music, PDF and Office files are already compressed internally, so they become only slightly smaller."),
        new HelpTopic("\uE896", "Extract an archive",
            "Open Extract Archive, pick the archive and choose where the files go: next to the archive, into a new folder named after the archive, or any folder you choose. Existing files are handled the way you choose (ask, replace, skip or keep both)."),
        new HelpTopic("\uE838", "Browse, edit and test archives",
            "Open Archive shows the files and folders inside an archive. Double-click folders to open them, search, sort by name, type, size or date, extract selected items, add files, delete or rename entries (ZIP), and test the archive's integrity."),
        new HelpTopic("\uE72E", "Passwords and encryption",
            "Turn on \"Protect with password\" when creating a ZIP. AES-256 is strong and opens in ZIPMASTER, 7-Zip, WinRAR and WinZip. ZipCrypto is weak but opens almost everywhere, including Windows Explorer. ZIP encrypts file contents; file names remain visible."),
        new HelpTopic("\uEC50", "Windows Explorer integration",
            "Right-click files or folders and choose ZIPMASTER → Add to ZIP, Compress with ZIPMASTER, Create ZIP Archive, Extract Here, Extract to New Folder or Open with ZIPMASTER. On Windows 11, select \"Show more options\" first. You can turn this on or off in Settings."),
        new HelpTopic("\uEA18", "Safety",
            "ZIPMASTER blocks archive entries that try to write outside the destination folder (\"Zip Slip\"), never extracts links, never runs extracted files, verifies every file's checksum, and writes archives through a temporary file so a failure never leaves a broken archive behind."),
        new HelpTopic("\uE9CE", "Troubleshooting",
            "\"Incorrect password\": check Caps Lock and the keyboard layout. \"Archive is damaged\": the download may be incomplete — download it again, then use Test Archive. \"File in use\": close the program that has the file open. Diagnostic logs are in Settings → Diagnostics."),
    };

    public IReadOnlyList<ShortcutItem> Shortcuts { get; } = new[]
    {
        new ShortcutItem("Ctrl + N", "Create a new archive"),
        new ShortcutItem("Ctrl + O", "Open an archive"),
        new ShortcutItem("Ctrl + E", "Extract an archive"),
        new ShortcutItem("Ctrl + ,", "Settings"),
        new ShortcutItem("F1", "Help"),
        new ShortcutItem("Ctrl + A", "Select all items in the archive browser"),
        new ShortcutItem("Enter", "Open the selected folder in the archive browser"),
        new ShortcutItem("Backspace", "Go up one folder in the archive browser"),
        new ShortcutItem("Delete", "Delete selected items from a ZIP archive"),
        new ShortcutItem("F2", "Rename the selected item in a ZIP archive"),
        new ShortcutItem("Ctrl + F", "Search inside the archive"),
    };

    public IReadOnlyList<FormatSupport> Formats { get; } = new[]
    {
        new FormatSupport("ZIP / ZIPX", "Yes", "Yes", "Yes", "Yes", "AES-256, ZipCrypto"),
        new FormatSupport("RAR (v4, v5)", "Yes", "Yes", "No ¹", "No", "Extract only"),
        new FormatSupport("7Z", "Yes", "Yes", "No ²", "No", "Extract only"),
        new FormatSupport("TAR", "Yes", "Yes", "Yes", "No", "—"),
        new FormatSupport("TAR.GZ / TGZ", "Yes", "Yes", "Yes", "No", "—"),
        new FormatSupport("TAR.BZ2 / TAR.XZ", "Yes", "Yes", "No", "No", "—"),
        new FormatSupport("GZ / BZ2 / XZ", "Yes", "Yes", "No", "No", "—"),
    };

    public string FormatNotes { get; } =
        "¹ RAR is a proprietary format: creating RAR archives requires a licence from RARLAB (WinRAR), and no open-source library may create them. ZIPMASTER opens and extracts RAR archives using SharpCompress.\n" +
        "² SharpCompress can read 7-Zip archives but cannot write them.";

    [RelayCommand]
    private void OpenManual() => ShellLauncher.OpenUserManual();

    public bool ManualAvailable => File.Exists(AppPaths.UserManualPath);
}

public sealed partial class AboutViewModel
{
    public string Version { get; } = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
    public string Publisher => "ZIPMASTER Software";
    public string Copyright { get; } =
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? "Copyright © 2026 ZIPMASTER Software";
    public string Runtime => RuntimeInformation.FrameworkDescription;
    public string OperatingSystem => RuntimeInformation.OSDescription;
    public string Architecture => RuntimeInformation.ProcessArchitecture.ToString();
    public string InstallFolder => AppPaths.InstallFolder;
    public string DataFolder => AppPaths.DataFolder;

    public IReadOnlyList<ComponentInfo> Components { get; } = new[]
    {
        new ComponentInfo(".NET 8 and WPF", "Application platform and user interface", "MIT"),
        new ComponentInfo("SharpCompress 0.38", "Reading and extracting ZIP, RAR, 7Z, TAR, GZIP, BZIP2 and XZ", "MIT"),
        new ComponentInfo("SharpZipLib 1.4", "Writing ZIP archives with AES-256 encryption", "MIT"),
        new ComponentInfo("System.IO.Compression", "GZIP compression for TAR.GZ archives", "MIT"),
        new ComponentInfo("CommunityToolkit.Mvvm 8.2", "MVVM infrastructure", "MIT"),
    };

    [RelayCommand]
    private void OpenDataFolder()
    {
        Directory.CreateDirectory(AppPaths.DataFolder);
        ShellLauncher.OpenFolder(AppPaths.DataFolder);
    }
}

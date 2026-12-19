namespace ZipMaster.Core.Shell;

/// <summary>One command in the ZIPMASTER right-click menu.</summary>
public sealed record ShellMenuCommand(string Key, string Text, string Argument, bool ArchivesOnly, bool SeparatorBefore = false);

/// <summary>
/// Single definition of the Windows Explorer integration (menu commands, file types, ProgID).
/// Used by the application (per-user registration) and verified against the installer script by the tests.
/// </summary>
public static class ShellLayout
{
    public const string MenuKey = "ZIPMASTER";
    public const string ProgId = "ZIPMASTER.Archive";
    public const string BackupValueName = "ZIPMASTER.Backup";
    public const string CapabilitiesKey = @"Software\ZIPMASTER Software\ZIPMASTER\Capabilities";

    /// <summary>Archive types ZIPMASTER registers for "Open with" and (optionally) as default program.</summary>
    public static readonly IReadOnlyList<string> ArchiveExtensions = new[]
    {
        ".zip", ".rar", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".xz",
    };

    /// <summary>Commands shown when right-clicking files.</summary>
    public static readonly IReadOnlyList<ShellMenuCommand> FileCommands = new[]
    {
        new ShellMenuCommand("01AddToZip", "Add to ZIP (same name)", "--add-to-zip", false),
        new ShellMenuCommand("02Compress", "Compress with ZIPMASTER...", "--compress", false),
        new ShellMenuCommand("03CreateZip", "Create ZIP Archive...", "--create", false),
        new ShellMenuCommand("04ExtractHere", "Extract Here", "--extract-here", true, SeparatorBefore: true),
        new ShellMenuCommand("05ExtractFolder", "Extract to New Folder", "--extract-folder", true),
        new ShellMenuCommand("06Open", "Open with ZIPMASTER", "--open", true),
        new ShellMenuCommand("07Test", "Test Archive", "--test", true),
    };

    /// <summary>Commands shown when right-clicking folders.</summary>
    public static readonly IReadOnlyList<ShellMenuCommand> FolderCommands = new[]
    {
        new ShellMenuCommand("01AddToZip", "Add to ZIP (same name)", "--add-to-zip", false),
        new ShellMenuCommand("02Compress", "Compress with ZIPMASTER...", "--compress", false),
        new ShellMenuCommand("03CreateZip", "Create ZIP Archive...", "--create", false),
    };

    /// <summary>Windows search filter that limits archive-only commands to archive files.</summary>
    public static string AppliesToArchives =>
        string.Join(" OR ", ArchiveExtensions.Select(e => $"System.FileName:\"*{e}\""));

    /// <summary>The command line Explorer runs for a menu command.</summary>
    public static string CommandLine(string executablePath, string argument) =>
        $"\"{executablePath}\" {argument} \"%1\"";
}

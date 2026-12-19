using System.IO;
using Microsoft.Win32;
using ZipMaster.App.Interop;
using ZipMaster.Core.Services;
using ZipMaster.Core.Shell;

namespace ZipMaster.App.Services;

public enum ShellIntegrationScope
{
    None,
    CurrentUser,
    AllUsers,
}

/// <summary>
/// Registers ZIPMASTER in the Windows Explorer right-click menu and (with the user's consent) as the
/// handler for archive files. The installer writes the same keys for all users; this class is used for
/// the per-user toggle in Settings and to clean up when ZIPMASTER is uninstalled.
/// </summary>
/// <remarks>
/// Windows 11 shows these "classic" commands under "Show more options" (Shift+F10). Adding items to
/// the compact Windows 11 menu requires a packaged (MSIX) COM extension, which is out of scope.
/// </remarks>
public sealed class ShellIntegrationService
{
    public const string ProgId = ShellLayout.ProgId;
    private const string MenuKey = ShellLayout.MenuKey;
    private const string BackupValue = ShellLayout.BackupValueName;
    private const string CapabilitiesKey = ShellLayout.CapabilitiesKey;

    private static IReadOnlyList<string> ArchiveExtensions => ShellLayout.ArchiveExtensions;

    /// <summary>Where the context menu is currently registered (checks the merged HKCR view).</summary>
    public ShellIntegrationScope GetContextMenuScope()
    {
        try
        {
            using (var user = Registry.CurrentUser.OpenSubKey($@"Software\Classes\*\shell\{MenuKey}"))
            {
                if (user is not null)
                {
                    return ShellIntegrationScope.CurrentUser;
                }
            }

            using var machine = Registry.LocalMachine.OpenSubKey($@"Software\Classes\*\shell\{MenuKey}");
            return machine is not null ? ShellIntegrationScope.AllUsers : ShellIntegrationScope.None;
        }
        catch (Exception)
        {
            return ShellIntegrationScope.None;
        }
    }

    public bool IsAssociatedForCurrentUser()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\.zip");
            return string.Equals(key?.GetValue(string.Empty) as string, ProgId, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Adds the right-click menu (and optionally file associations) for the current user.</summary>
    public void Register(bool associate)
    {
        var exe = AppPaths.ExecutablePath;
        using var classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes", writable: true);

        WriteMenu(classes, @"*\shell\" + MenuKey, exe, ShellLayout.FileCommands);
        WriteMenu(classes, @"Directory\shell\" + MenuKey, exe, ShellLayout.FolderCommands);
        WriteProgId(classes, exe);

        foreach (var extension in ArchiveExtensions)
        {
            using var openWith = classes.CreateSubKey($@"{extension}\OpenWithProgids", writable: true);
            openWith.SetValue(ProgId, Array.Empty<byte>(), RegistryValueKind.None);
        }

        using (var app = classes.CreateSubKey(@"Applications\ZIPMASTER.exe", writable: true))
        {
            app.SetValue("FriendlyAppName", "ZIPMASTER");
            using var types = app.CreateSubKey("SupportedTypes", writable: true);
            foreach (var extension in ArchiveExtensions)
            {
                types.SetValue(extension, string.Empty);
            }

            using var command = app.CreateSubKey(@"shell\open\command", writable: true);
            command.SetValue(string.Empty, $"\"{exe}\" \"%1\"");
        }

        using (var capabilities = Registry.CurrentUser.CreateSubKey(CapabilitiesKey, writable: true))
        {
            capabilities.SetValue("ApplicationName", "ZIPMASTER");
            capabilities.SetValue("ApplicationDescription", "Create, open and extract ZIP, RAR, 7Z and TAR archives.");
            capabilities.SetValue("ApplicationIcon", $"\"{exe}\",0");
            using var associations = capabilities.CreateSubKey("FileAssociations", writable: true);
            foreach (var extension in ArchiveExtensions)
            {
                associations.SetValue(extension, ProgId);
            }
        }

        using (var registered = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications", writable: true))
        {
            registered.SetValue("ZIPMASTER", CapabilitiesKey);
        }

        if (associate)
        {
            SetDefaultAssociations(classes);
        }

        NotifyShell();
        AppLog.Info($"Explorer integration registered for the current user (associate={associate}).");
    }

    /// <summary>Removes everything <see cref="Register"/> added for the current user.</summary>
    public void Unregister()
    {
        try
        {
            using var classes = Registry.CurrentUser.OpenSubKey(@"Software\Classes", writable: true);
            if (classes is not null)
            {
                classes.DeleteSubKeyTree(@"*\shell\" + MenuKey, throwOnMissingSubKey: false);
                classes.DeleteSubKeyTree(@"Directory\shell\" + MenuKey, throwOnMissingSubKey: false);
                classes.DeleteSubKeyTree(@"Applications\ZIPMASTER.exe", throwOnMissingSubKey: false);
                RemoveDefaultAssociations(classes);

                foreach (var extension in ArchiveExtensions)
                {
                    using var openWith = classes.OpenSubKey($@"{extension}\OpenWithProgids", writable: true);
                    openWith?.DeleteValue(ProgId, throwOnMissingValue: false);
                }

                classes.DeleteSubKeyTree(ProgId, throwOnMissingSubKey: false);
            }

            using (var registered = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", writable: true))
            {
                registered?.DeleteValue("ZIPMASTER", throwOnMissingValue: false);
            }

            Registry.CurrentUser.DeleteSubKeyTree(@"Software\ZIPMASTER Software", throwOnMissingSubKey: false);
        }
        finally
        {
            NotifyShell();
        }

        AppLog.Info("Explorer integration removed for the current user.");
    }

    private static void WriteMenu(RegistryKey classes, string path, string exe, IEnumerable<ShellMenuCommand> commands)
    {
        classes.DeleteSubKeyTree(path, throwOnMissingSubKey: false);
        using var root = classes.CreateSubKey(path, writable: true);
        root.SetValue("MUIVerb", "ZIPMASTER");
        root.SetValue("Icon", $"\"{exe}\",0");
        root.SetValue("SubCommands", string.Empty);

        foreach (var command in commands)
        {
            using var verb = root.CreateSubKey($@"shell\{command.Key}", writable: true);
            verb.SetValue("MUIVerb", command.Text);
            verb.SetValue("Icon", $"\"{exe}\",0");
            if (command.ArchivesOnly)
            {
                verb.SetValue("AppliesTo", ShellLayout.AppliesToArchives);
            }

            if (command.SeparatorBefore)
            {
                verb.SetValue("CommandFlags", 0x20, RegistryValueKind.DWord); // ECF_SEPARATORBEFORE
            }

            using var cmd = verb.CreateSubKey("command", writable: true);
            cmd.SetValue(string.Empty, ShellLayout.CommandLine(exe, command.Argument));
        }
    }

    private static void WriteProgId(RegistryKey classes, string exe)
    {
        using var progId = classes.CreateSubKey(ProgId, writable: true);
        progId.SetValue(string.Empty, "ZIPMASTER Archive");
        progId.SetValue("FriendlyTypeName", "ZIPMASTER Archive");
        var icon = File.Exists(AppPaths.ArchiveIconPath) ? $"\"{AppPaths.ArchiveIconPath}\"" : $"\"{exe}\",0";
        using (var defaultIcon = progId.CreateSubKey("DefaultIcon", writable: true))
        {
            defaultIcon.SetValue(string.Empty, icon);
        }

        using (var open = progId.CreateSubKey(@"shell\open", writable: true))
        {
            open.SetValue(string.Empty, "Open with ZIPMASTER");
        }

        using (var command = progId.CreateSubKey(@"shell\open\command", writable: true))
        {
            command.SetValue(string.Empty, $"\"{exe}\" \"%1\"");
        }

        using (var extract = progId.CreateSubKey(@"shell\extract", writable: true))
        {
            extract.SetValue(string.Empty, "Extract Here");
            using var command = extract.CreateSubKey("command", writable: true);
            command.SetValue(string.Empty, $"\"{exe}\" --extract-here \"%1\"");
        }
    }

    private static void SetDefaultAssociations(RegistryKey classes)
    {
        foreach (var extension in ArchiveExtensions)
        {
            using var key = classes.CreateSubKey(extension, writable: true);
            var current = key.GetValue(string.Empty) as string;
            if (!string.IsNullOrEmpty(current) && !current.Equals(ProgId, StringComparison.OrdinalIgnoreCase))
            {
                key.SetValue(BackupValue, current);
            }

            key.SetValue(string.Empty, ProgId);
        }
    }

    private static void RemoveDefaultAssociations(RegistryKey classes)
    {
        foreach (var extension in ArchiveExtensions)
        {
            using var key = classes.OpenSubKey(extension, writable: true);
            if (key is null)
            {
                continue;
            }

            if (string.Equals(key.GetValue(string.Empty) as string, ProgId, StringComparison.OrdinalIgnoreCase))
            {
                if (key.GetValue(BackupValue) is string backup && backup.Length > 0)
                {
                    key.SetValue(string.Empty, backup);
                }
                else
                {
                    key.DeleteValue(string.Empty, throwOnMissingValue: false);
                }
            }

            key.DeleteValue(BackupValue, throwOnMissingValue: false);
        }
    }

    private static void NotifyShell()
    {
        try
        {
            NativeMethods.SHChangeNotify(NativeMethods.SHCNE_ASSOCCHANGED, NativeMethods.SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
        }
        catch (Exception)
        {
            // Explorer will pick up the change after a restart.
        }
    }
}

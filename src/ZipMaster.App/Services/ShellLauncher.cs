using System.Diagnostics;
using System.IO;
using ZipMaster.Core.Services;

namespace ZipMaster.App.Services;

/// <summary>
/// Opens folders in File Explorer and documentation in the default viewer.
/// ZIPMASTER never runs extracted files.
/// </summary>
public static class ShellLauncher
{
    public static void OpenFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return;
        }

        Start("explorer.exe", $"\"{folder}\"");
    }

    /// <summary>Opens File Explorer with the given file selected.</summary>
    public static void ShowInExplorer(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        if (File.Exists(path))
        {
            Start("explorer.exe", $"/select,\"{path}\"");
        }
        else
        {
            OpenFolder(Path.GetDirectoryName(path));
        }
    }

    public static void OpenUserManual()
    {
        var manual = AppPaths.UserManualPath;
        if (File.Exists(manual))
        {
            OpenDocument(manual);
        }
    }

    public static void OpenDefaultAppsSettings() => OpenDocument("ms-settings:defaultapps");

    private static void OpenDocument(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "Open " + target);
        }
    }

    private static void Start(string file, string arguments)
    {
        try
        {
            Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, $"Start {file} {arguments}");
        }
    }
}

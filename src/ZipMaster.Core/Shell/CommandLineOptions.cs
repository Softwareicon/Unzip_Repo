using ZipMaster.Core.Models;

namespace ZipMaster.Core.Shell;

public enum StartupAction
{
    None,
    Open,
    AddToZip,
    Compress,
    Create,
    ExtractHere,
    ExtractToFolder,
    Test,
    RegisterShell,
    UnregisterShell,
    SelfTest,
}

/// <summary>
/// Parses the command line used by Windows Explorer integration, e.g.
/// <c>ZIPMASTER.exe --extract-here "C:\Downloads\photos.zip"</c>.
/// </summary>
public sealed class CommandLineOptions
{
    public StartupAction Action { get; private init; } = StartupAction.None;
    public IReadOnlyList<string> Paths { get; private init; } = Array.Empty<string>();
    public bool Associate { get; private init; }
    public bool Quiet { get; private init; }

    /// <summary>Actions started from Explorer that may be invoked once per selected file and are merged.</summary>
    public bool IsBatchable => Action is StartupAction.AddToZip or StartupAction.Compress or StartupAction.Create
        or StartupAction.ExtractHere or StartupAction.ExtractToFolder;

    /// <summary>Actions that run without the main window.</summary>
    public bool IsHeadless => Action is StartupAction.AddToZip or StartupAction.ExtractHere or StartupAction.ExtractToFolder
        or StartupAction.Test;

    public static CommandLineOptions Parse(IReadOnlyList<string> args)
    {
        var action = StartupAction.None;
        var paths = new List<string>();
        var associate = false;
        var quiet = false;

        foreach (var raw in args)
        {
            var arg = raw.Trim();
            if (arg.Length == 0)
            {
                continue;
            }

            if (arg.StartsWith("--", StringComparison.Ordinal) || (arg.StartsWith('/') && arg.Length > 1 && !arg.Contains('\\') && arg.IndexOf('/', 1) < 0))
            {
                switch (arg.TrimStart('-', '/').ToLowerInvariant())
                {
                    case "open": action = StartupAction.Open; break;
                    case "add-to-zip": action = StartupAction.AddToZip; break;
                    case "compress": action = StartupAction.Compress; break;
                    case "create": action = StartupAction.Create; break;
                    case "extract-here": action = StartupAction.ExtractHere; break;
                    case "extract-folder": action = StartupAction.ExtractToFolder; break;
                    case "test": action = StartupAction.Test; break;
                    case "register-shell": action = StartupAction.RegisterShell; break;
                    case "unregister-shell": action = StartupAction.UnregisterShell; break;
                    case "self-test": action = StartupAction.SelfTest; break;
                    case "associate": associate = true; break;
                    case "quiet": quiet = true; break;
                }

                continue;
            }

            paths.Add(arg.Trim('"'));
        }

        // "ZIPMASTER.exe file" (double-click / Open with): archives open in the browser,
        // anything else opens the Create Archive page with the item selected.
        if (action == StartupAction.None && paths.Count > 0)
        {
            action = paths.Count == 1 && File.Exists(paths[0]) && ArchiveFormatInfo.HasArchiveExtension(paths[0])
                ? StartupAction.Open
                : StartupAction.Create;
        }

        return new CommandLineOptions { Action = action, Paths = paths, Associate = associate, Quiet = quiet };
    }
}

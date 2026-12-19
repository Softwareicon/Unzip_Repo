using System.Text;

namespace ZipMaster.Core.Utilities;

/// <summary>
/// Protects extraction against "Zip Slip" / path traversal and against names Windows cannot store.
/// Every entry path is validated before a single byte is written.
/// </summary>
public static class PathSafety
{
    // Characters Windows does not allow in file names (checked on every OS so behaviour is identical).
    private static readonly char[] InvalidNameChars = { '<', '>', ':', '"', '|', '?', '*', '\\', '/' };

    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>Normalises an archive key: forward slashes, no leading "./" or "/", no trailing slash.</summary>
    public static string NormalizeEntryPath(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return string.Empty;
        }

        var path = key.Replace('\\', '/');
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p != ".");
        return string.Join('/', parts);
    }

    /// <summary>
    /// Checks an entry name exactly as it is stored in the archive, before <see cref="NormalizeEntryPath"/>
    /// removes leading slashes for display. Absolute names ("/etc/passwd", "C:\Windows\...",
    /// "\\server\share\...") and names that climb with ".." are never extracted, even though their
    /// normalised form would land inside the destination folder.
    /// </summary>
    public static bool IsUnsafeArchiveKey(string? rawKey, out string reason)
    {
        reason = string.Empty;
        if (string.IsNullOrEmpty(rawKey))
        {
            return false;
        }

        var key = rawKey.Replace('\\', '/');
        if (key.StartsWith('/') || (key.Length >= 2 && key[1] == ':'))
        {
            reason = "the entry uses an absolute path";
            return true;
        }

        if (key.Split('/').Any(segment => segment == ".."))
        {
            reason = "the entry tries to leave the destination folder using \"..\"";
            return true;
        }

        return false;
    }

    /// <summary>
    /// Resolves where an archive entry would be written and verifies the result stays inside
    /// <paramref name="destinationRoot"/>. Returns false (with a reason) for unsafe entries.
    /// </summary>
    public static bool TryGetSafeDestination(string destinationRoot, string entryPath, out string fullPath, out string reason)
    {
        fullPath = string.Empty;
        reason = string.Empty;

        if (string.IsNullOrWhiteSpace(entryPath))
        {
            reason = "the entry has an empty name";
            return false;
        }

        if (entryPath.IndexOf('\0') >= 0)
        {
            reason = "the entry name contains a null character";
            return false;
        }

        var root = Path.GetFullPath(destinationRoot);
        var rootWithSeparator = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;

        var normalized = entryPath.Replace('\\', '/');

        // Absolute paths ("/etc/passwd", "C:/Windows/...", "//server/share") are never allowed.
        if (normalized.StartsWith('/') || (normalized.Length >= 2 && normalized[1] == ':'))
        {
            reason = "the entry uses an absolute path";
            return false;
        }

        var segments = new List<string>();
        foreach (var raw in normalized.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (raw == ".")
            {
                continue;
            }

            if (raw == "..")
            {
                reason = "the entry tries to leave the destination folder using \"..\"";
                return false;
            }

            segments.Add(SanitizeSegment(raw));
        }

        if (segments.Count == 0)
        {
            reason = "the entry has an empty name";
            return false;
        }

        var combined = Path.GetFullPath(Path.Combine(root, Path.Combine(segments.ToArray())));
        if (!combined.StartsWith(rootWithSeparator, PathComparison))
        {
            reason = "the entry would be written outside the destination folder";
            return false;
        }

        fullPath = combined;
        return true;
    }

    /// <summary>Makes a single path segment safe for Windows (invalid characters, trailing dots, device names).</summary>
    public static string SanitizeSegment(string segment)
    {
        var builder = new StringBuilder(segment.Length);
        foreach (var c in segment)
        {
            builder.Append(c < 32 || Array.IndexOf(InvalidNameChars, c) >= 0 ? '_' : c);
        }

        // Windows silently drops trailing dots and spaces, which could merge two different entries.
        var result = builder.ToString().TrimEnd('.', ' ');
        if (result.Length == 0)
        {
            result = "_";
        }

        var stem = result.Split('.')[0];
        if (ReservedDeviceNames.Contains(stem))
        {
            result = "_" + result;
        }

        return result;
    }

    /// <summary>Validates a new name typed by the user (rename inside an archive).</summary>
    public static bool IsValidEntryName(string name, out string reason)
    {
        reason = string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            reason = "The name cannot be empty.";
            return false;
        }

        if (name.IndexOfAny(InvalidNameChars) >= 0 || name.Any(c => c < 32))
        {
            reason = "The name cannot contain any of these characters: \\ / : * ? \" < > |";
            return false;
        }

        if (name is "." or ".." || name.EndsWith('.') || name.EndsWith(' '))
        {
            reason = "The name cannot end with a dot or a space.";
            return false;
        }

        if (ReservedDeviceNames.Contains(name.Split('.')[0]))
        {
            reason = $"\"{name}\" is reserved by Windows.";
            return false;
        }

        return true;
    }

    /// <summary>True when <paramref name="path"/> is the same as, or inside, <paramref name="folder"/>.</summary>
    public static bool IsSameOrInside(string path, string folder)
    {
        var full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return full.Equals(root, PathComparison) || full.StartsWith(root + Path.DirectorySeparatorChar, PathComparison);
    }
}

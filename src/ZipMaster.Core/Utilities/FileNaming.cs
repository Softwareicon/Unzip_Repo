namespace ZipMaster.Core.Utilities;

/// <summary>Helpers for producing unique, non-conflicting file and entry names.</summary>
public static class FileNaming
{
    /// <summary>Returns <paramref name="path"/> or "name (2).ext", "name (3).ext"... for the first free name.</summary>
    public static string GetUniqueFilePath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return path;
        }

        var directory = Path.GetDirectoryName(path) ?? string.Empty;
        var (stem, extension) = SplitName(Path.GetFileName(path));
        for (var i = 2; i < 100_000; i++)
        {
            var candidate = Path.Combine(directory, $"{stem} ({i}){extension}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException($"Could not find a free name for {path}.");
    }

    /// <summary>Returns a folder path that does not exist yet ("Folder", "Folder (2)", ...).</summary>
    public static string GetUniqueDirectoryPath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return path;
        }

        for (var i = 2; i < 100_000; i++)
        {
            var candidate = $"{path} ({i})";
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException($"Could not find a free name for {path}.");
    }

    /// <summary>Makes <paramref name="name"/> unique within <paramref name="used"/> (case-insensitive) and records it.</summary>
    public static string MakeUnique(string name, ISet<string> used)
    {
        if (used.Add(name))
        {
            return name;
        }

        // Base the new name on the one already taken ("a/x.txt" + "a/X.txt" → "a/x (2).txt"), so a
        // folder that differs only in letter case does not turn into a second folder on Windows.
        name = ExistingSpelling(name, used);
        var slash = name.LastIndexOf('/');
        var folder = slash >= 0 ? name[..(slash + 1)] : string.Empty;
        var (stem, extension) = SplitName(slash >= 0 ? name[(slash + 1)..] : name);
        for (var i = 2; ; i++)
        {
            var candidate = $"{folder}{stem} ({i}){extension}";
            if (used.Add(candidate))
            {
                return candidate;
            }
        }
    }

    private static string ExistingSpelling(string name, ISet<string> used)
    {
        if (used is HashSet<string> set && set.TryGetValue(name, out var stored))
        {
            return stored;
        }

        return used.FirstOrDefault(u => string.Equals(u, name, StringComparison.OrdinalIgnoreCase)) ?? name;
    }

    /// <summary>Splits "report.tar.gz" into ("report", ".tar.gz") and "photo.jpg" into ("photo", ".jpg").</summary>
    public static (string Stem, string Extension) SplitName(string fileName)
    {
        var lower = fileName.ToLowerInvariant();
        foreach (var multi in new[] { ".tar.gz", ".tar.bz2", ".tar.xz" })
        {
            if (lower.EndsWith(multi) && fileName.Length > multi.Length)
            {
                return (fileName[..^multi.Length], fileName[^multi.Length..]);
            }
        }

        var extension = Path.GetExtension(fileName);
        var stem = fileName[..^extension.Length];
        if (stem.Length == 0)
        {
            return (fileName, string.Empty);
        }

        return (stem, extension);
    }

    /// <summary>Replaces characters that are not allowed in Windows file names.</summary>
    public static string SanitizeFileName(string name) => PathSafety.SanitizeSegment(name.Trim());
}

using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Archives;

/// <summary>A file or folder on disk and the name it will get inside the archive.</summary>
internal sealed record PlannedItem(string SourcePath, string EntryName, bool IsDirectory, long Size, DateTime LastWriteTime);

internal sealed class SourcePlan
{
    public List<PlannedItem> Items { get; } = new();
    public List<string> Warnings { get; } = new();
    public int FileCount => Items.Count(i => !i.IsDirectory);
    public int FolderCount => Items.Count(i => i.IsDirectory);
    public long TotalBytes => Items.Where(i => !i.IsDirectory).Sum(i => i.Size);
}

/// <summary>
/// Walks the selected files and folders and decides the entry name of every item. Hidden files are
/// included (as WinRAR and 7-Zip do), linked folders (junctions/symlinks) are not followed to avoid loops,
/// and duplicate names are made unique instead of being silently overwritten.
/// </summary>
internal static class SourcePlanner
{
    public static SourcePlan Build(
        IEnumerable<string> sources,
        bool preserveStructure,
        IReadOnlyCollection<string> excludedPaths,
        string targetFolder,
        ISet<string>? usedNames,
        CancellationToken ct)
    {
        var plan = new SourcePlan();
        var used = usedNames ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var prefix = PathSafety.NormalizeEntryPath(targetFolder);
        if (prefix.Length > 0)
        {
            prefix += "/";
        }

        var excluded = new HashSet<string>(
            excludedPaths.Select(Path.GetFullPath),
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        foreach (var source in sources)
        {
            ct.ThrowIfCancellationRequested();
            string full;
            try
            {
                full = Path.GetFullPath(source);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                plan.Warnings.Add($"Skipped invalid path \"{source}\".");
                continue;
            }

            if (File.Exists(full))
            {
                if (excluded.Contains(full))
                {
                    continue;
                }

                var info = new FileInfo(full);
                var name = FileNaming.MakeUnique(prefix + info.Name, used);
                plan.Items.Add(new PlannedItem(full, name, false, info.Length, info.LastWriteTime));
            }
            else if (Directory.Exists(full))
            {
                AddDirectory(plan, full, preserveStructure, prefix, used, excluded, ct);
            }
            else
            {
                plan.Warnings.Add($"\"{source}\" was not found and was skipped.");
            }
        }

        return plan;
    }

    private static void AddDirectory(
        SourcePlan plan,
        string root,
        bool preserveStructure,
        string prefix,
        ISet<string> used,
        HashSet<string> excluded,
        CancellationToken ct)
    {
        var rootInfo = new DirectoryInfo(root);
        var rootName = rootInfo.Name.TrimEnd(':', '\\', '/');
        if (string.IsNullOrWhiteSpace(rootName))
        {
            rootName = "Drive";
        }

        rootName = PathSafety.SanitizeSegment(rootName);
        string rootEntry = string.Empty;
        if (preserveStructure)
        {
            rootEntry = FileNaming.MakeUnique(prefix + rootName, used);
            plan.Items.Add(new PlannedItem(root, rootEntry, true, 0, SafeLastWrite(rootInfo)));
        }

        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            AttributesToSkip = 0, // include hidden and system files
            ReturnSpecialDirectories = false,
        };

        var stack = new Stack<(DirectoryInfo Dir, string EntryPrefix)>();
        stack.Push((rootInfo, rootEntry));

        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var (dir, entryPrefix) = stack.Pop();
            IEnumerable<FileSystemInfo> children;
            try
            {
                children = dir.EnumerateFileSystemInfos("*", options).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                plan.Warnings.Add($"Could not read folder \"{dir.FullName}\": {ex.Message}");
                continue;
            }

            foreach (var child in children)
            {
                if (child is DirectoryInfo subDir)
                {
                    if ((subDir.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        plan.Warnings.Add($"Linked folder \"{subDir.FullName}\" was not followed (junction or symbolic link).");
                        continue;
                    }

                    if (preserveStructure)
                    {
                        var entry = entryPrefix + "/" + subDir.Name;
                        used.Add(entry);
                        plan.Items.Add(new PlannedItem(subDir.FullName, entry, true, 0, SafeLastWrite(subDir)));
                        stack.Push((subDir, entry));
                    }
                    else
                    {
                        stack.Push((subDir, string.Empty));
                    }
                }
                else if (child is FileInfo file)
                {
                    if (excluded.Contains(file.FullName))
                    {
                        continue;
                    }

                    var entryName = preserveStructure
                        ? entryPrefix + "/" + file.Name
                        : prefix + file.Name;
                    entryName = FileNaming.MakeUnique(entryName, used);
                    long length;
                    try
                    {
                        length = file.Length;
                    }
                    catch (IOException)
                    {
                        length = 0;
                    }

                    plan.Items.Add(new PlannedItem(file.FullName, entryName, false, length, SafeLastWrite(file)));
                }
            }
        }
    }

    private static DateTime SafeLastWrite(FileSystemInfo info)
    {
        try
        {
            var time = info.LastWriteTime;
            return time.Year < 1980 ? new DateTime(1980, 1, 1, 0, 0, 0, DateTimeKind.Local) : time;
        }
        catch (IOException)
        {
            return DateTime.Now;
        }
    }
}

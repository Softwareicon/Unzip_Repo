using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Archives;

/// <summary>A set of selected entries; selecting a folder selects everything inside it.</summary>
internal sealed class EntrySelection
{
    private readonly HashSet<string> _exact = new(StringComparer.Ordinal);
    private readonly List<string> _folderPrefixes = new();

    public EntrySelection(IEnumerable<string>? paths)
    {
        if (paths is null)
        {
            return;
        }

        foreach (var raw in paths)
        {
            var path = PathSafety.NormalizeEntryPath(raw);
            if (path.Length == 0)
            {
                continue;
            }

            _exact.Add(path);
            _folderPrefixes.Add(path + "/");
        }
    }

    public bool IsActive => _exact.Count > 0;

    public bool Matches(string path)
    {
        if (!IsActive || _exact.Contains(path))
        {
            return true;
        }

        foreach (var prefix in _folderPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}

using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZipMaster.App.Services;
using ZipMaster.App.Views.Dialogs;
using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.App.ViewModels;

public enum SortColumn
{
    Name,
    Type,
    Size,
    Packed,
    Date,
}

/// <summary>
/// Archive browser: navigate folders inside an archive, search, sort, and extract / add / delete /
/// rename / test entries. Editing is available for ZIP archives.
/// </summary>
public sealed partial class ArchiveBrowserViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private ArchiveContents? _contents;
    private Dictionary<string, FolderNode> _folders = new(StringComparer.Ordinal);
    private IReadOnlyList<ArchiveItemViewModel> _selected = Array.Empty<ArchiveItemViewModel>();

    public ArchiveBrowserViewModel(MainViewModel main)
    {
        _main = main;
    }

    /// <summary>Raised when the view should select every row.</summary>
    public event Action? SelectAllRequested;

    public ObservableCollection<ArchiveItemViewModel> Items { get; } = new();
    public ObservableCollection<BreadcrumbItem> Breadcrumbs { get; } = new();

    public IReadOnlyList<Option<SortColumn>> SortOptions { get; } = new[]
    {
        new Option<SortColumn>(SortColumn.Name, "Name"),
        new Option<SortColumn>(SortColumn.Type, "Type"),
        new Option<SortColumn>(SortColumn.Size, "Size"),
        new Option<SortColumn>(SortColumn.Packed, "Compressed size"),
        new Option<SortColumn>(SortColumn.Date, "Date modified"),
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen), nameof(ArchiveName))]
    [NotifyCanExecuteChangedFor(nameof(ExtractAllCommand), nameof(TestCommand), nameof(RefreshCommand), nameof(CloseArchiveCommand),
        nameof(AddFilesCommand), nameof(AddFolderCommand))]
    private string _archivePath = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UpCommand))]
    private string _currentFolder = string.Empty;

    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private SortColumn _sortColumn = SortColumn.Name;
    [ObservableProperty] private bool _sortDescending;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _formatText = string.Empty;
    [ObservableProperty] private string _statsText = string.Empty;
    [ObservableProperty] private string _selectionText = string.Empty;
    [ObservableProperty] private bool _isEncrypted;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddFilesCommand), nameof(AddFolderCommand), nameof(DeleteSelectedCommand), nameof(RenameSelectedCommand))]
    private bool _canModify;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExtractSelectedCommand), nameof(DeleteSelectedCommand), nameof(RenameSelectedCommand))]
    private int _selectedCount;

    public bool IsOpen => !string.IsNullOrEmpty(ArchivePath);
    public string ArchiveName => Path.GetFileName(ArchivePath);
    public bool IsSearching => !string.IsNullOrWhiteSpace(SearchText);
    public string? Password { get; private set; }

    public string ReadOnlyReason => CanModify
        ? string.Empty
        : "This archive format is read-only in ZIPMASTER: you can browse, extract and test it. Adding, deleting and renaming is available for ZIP archives.";

    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(IsSearching));
        RefreshItems();
    }

    partial void OnSortColumnChanged(SortColumn value) => RefreshItems();

    partial void OnSortDescendingChanged(bool value) => RefreshItems();

    partial void OnCurrentFolderChanged(string value)
    {
        RefreshBreadcrumbs();
        RefreshItems();
    }

    partial void OnCanModifyChanged(bool value) => OnPropertyChanged(nameof(ReadOnlyReason));

    /// <summary>Opens an archive (asks for a password when its file list is encrypted).</summary>
    public async Task LoadAsync(string path, string? password = null, string? keepFolder = null)
    {
        IsLoading = true;
        try
        {
            var (contents, finalPassword) = await AppServices.Workflows.OpenAsync(path, password ?? (PathEquals(path, ArchivePath) ? Password : null));
            if (contents is null)
            {
                return;
            }

            _contents = contents;
            Password = finalPassword;
            ArchivePath = contents.ArchivePath;
            CanModify = contents.CanModify;
            IsEncrypted = contents.HasEncryptedEntries;
            FormatText = contents.FormatDisplayName;
            var ratio = contents.TotalSize > 0 && contents.SizesKnown
                ? $" · {Math.Max(0, 100 - contents.ArchiveFileSize * 100.0 / contents.TotalSize):0}% smaller"
                : string.Empty;
            StatsText = $"{contents.FileCount:N0} files · {contents.FolderCount:N0} folders · " +
                        (contents.SizesKnown ? $"{SizeFormatter.Format(contents.TotalSize)} → " : string.Empty) +
                        SizeFormatter.Format(contents.ArchiveFileSize) + ratio;
            BuildTree(contents);
            SearchText = string.Empty;
            var folder = keepFolder is not null && _folders.ContainsKey(keepFolder) ? keepFolder : string.Empty;
            if (CurrentFolder == folder)
            {
                RefreshBreadcrumbs();
                RefreshItems();
            }
            else
            {
                CurrentFolder = folder;
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static bool PathEquals(string a, string b) =>
        !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) &&
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------ tree

    private sealed class FolderNode
    {
        public required string Path { get; init; }
        public required string Name { get; init; }
        public Dictionary<string, FolderNode> Folders { get; } = new(StringComparer.Ordinal);
        public List<ArchiveEntryInfo> Files { get; } = new();
        public long Size { get; set; }
        public long Packed { get; set; }
        public int FileCount { get; set; }
        public DateTime? Modified { get; set; }
        public bool Encrypted { get; set; }
    }

    private void BuildTree(ArchiveContents contents)
    {
        var folders = new Dictionary<string, FolderNode>(StringComparer.Ordinal)
        {
            [string.Empty] = new FolderNode { Path = string.Empty, Name = contents.FormatDisplayName },
        };

        FolderNode Ensure(string folderPath)
        {
            if (folders.TryGetValue(folderPath, out var node))
            {
                return node;
            }

            var slash = folderPath.LastIndexOf('/');
            var parentPath = slash >= 0 ? folderPath[..slash] : string.Empty;
            var parent = Ensure(parentPath);
            node = new FolderNode { Path = folderPath, Name = slash >= 0 ? folderPath[(slash + 1)..] : folderPath };
            parent.Folders[node.Name] = node;
            folders[folderPath] = node;
            return node;
        }

        foreach (var entry in contents.Entries)
        {
            if (entry.IsDirectory)
            {
                var dir = Ensure(entry.Path);
                dir.Modified ??= entry.Modified;
                continue;
            }

            var parentNode = Ensure(entry.ParentPath);
            parentNode.Files.Add(entry);

            // Roll sizes up to every ancestor folder.
            var current = entry.ParentPath;
            while (true)
            {
                var node = folders[current];
                node.Size += Math.Max(0, entry.Size);
                node.Packed += Math.Max(0, entry.CompressedSize);
                node.FileCount++;
                node.Encrypted |= entry.IsEncrypted;
                if (entry.Modified is { } m && (node.Modified is null || m > node.Modified))
                {
                    node.Modified = m;
                }

                if (current.Length == 0)
                {
                    break;
                }

                var slash = current.LastIndexOf('/');
                current = slash >= 0 ? current[..slash] : string.Empty;
            }
        }

        _folders = folders;
    }

    private void RefreshBreadcrumbs()
    {
        Breadcrumbs.Clear();
        Breadcrumbs.Add(new BreadcrumbItem(ArchiveName, string.Empty));
        if (string.IsNullOrEmpty(CurrentFolder))
        {
            return;
        }

        var parts = CurrentFolder.Split('/');
        for (var i = 0; i < parts.Length; i++)
        {
            Breadcrumbs.Add(new BreadcrumbItem(parts[i], string.Join('/', parts.Take(i + 1))));
        }
    }

    private void RefreshItems()
    {
        Items.Clear();
        if (_contents is null)
        {
            UpdateSelection(Array.Empty<ArchiveItemViewModel>());
            return;
        }

        IEnumerable<ArchiveItemViewModel> items;
        if (IsSearching)
        {
            var term = SearchText.Trim();
            var folderMatches = _folders.Values
                .Where(f => f.Path.Length > 0 && f.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase))
                .Select(ToItem);
            var fileMatches = _contents.Entries
                .Where(e => !e.IsDirectory && e.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase))
                .Select(ToItem);
            items = folderMatches.Concat(fileMatches);
        }
        else if (_folders.TryGetValue(CurrentFolder, out var folder))
        {
            items = folder.Folders.Values.Select(ToItem).Concat(folder.Files.Select(ToItem));
        }
        else
        {
            items = Array.Empty<ArchiveItemViewModel>();
        }

        foreach (var item in Sort(items))
        {
            Items.Add(item);
        }

        UpdateSelection(Array.Empty<ArchiveItemViewModel>());
    }

    private IEnumerable<ArchiveItemViewModel> Sort(IEnumerable<ArchiveItemViewModel> items)
    {
        // Folders always stay above files, like in File Explorer.
        var ordered = items.OrderBy(i => i.IsFolder ? 0 : 1);
        IOrderedEnumerable<ArchiveItemViewModel> sorted = SortColumn switch
        {
            SortColumn.Type => SortDescending
                ? ordered.ThenByDescending(i => i.TypeName, StringComparer.CurrentCultureIgnoreCase)
                : ordered.ThenBy(i => i.TypeName, StringComparer.CurrentCultureIgnoreCase),
            SortColumn.Size => SortDescending ? ordered.ThenByDescending(i => i.Size) : ordered.ThenBy(i => i.Size),
            SortColumn.Packed => SortDescending ? ordered.ThenByDescending(i => i.PackedSize) : ordered.ThenBy(i => i.PackedSize),
            SortColumn.Date => SortDescending
                ? ordered.ThenByDescending(i => i.Modified ?? DateTime.MinValue)
                : ordered.ThenBy(i => i.Modified ?? DateTime.MinValue),
            _ => SortDescending
                ? ordered.ThenByDescending(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
                : ordered.ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase),
        };
        return sorted.ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase);
    }

    private ArchiveItemViewModel ToItem(FolderNode folder) => new()
    {
        Name = folder.Name,
        FullPath = folder.Path,
        IsFolder = true,
        Size = folder.Size,
        PackedSize = folder.Packed,
        Modified = folder.Modified,
        IsEncrypted = folder.Encrypted,
        FileCount = folder.Folders.Count + folder.Files.Count,
        Location = ParentOf(folder.Path),
    };

    private static ArchiveItemViewModel ToItem(ArchiveEntryInfo entry) => new()
    {
        Name = entry.Name,
        FullPath = entry.Path,
        IsFolder = false,
        Size = entry.Size,
        PackedSize = entry.CompressedSize,
        Modified = entry.Modified,
        IsEncrypted = entry.IsEncrypted,
        Location = entry.ParentPath,
    };

    private static string ParentOf(string path)
    {
        var slash = path.LastIndexOf('/');
        return slash >= 0 ? path[..slash] : string.Empty;
    }

    /// <summary>Called by the view whenever the grid selection changes.</summary>
    public void UpdateSelection(IReadOnlyList<ArchiveItemViewModel> selected)
    {
        _selected = selected;
        SelectedCount = selected.Count;
        if (selected.Count == 0)
        {
            SelectionText = Items.Count == 0 ? string.Empty : $"{Items.Count:N0} item(s)";
        }
        else
        {
            var size = selected.Sum(s => Math.Max(0, s.Size));
            SelectionText = $"{selected.Count:N0} of {Items.Count:N0} selected · {SizeFormatter.Format(size)}";
        }
    }

    // ------------------------------------------------------------ navigation commands

    [RelayCommand]
    private async Task OpenArchive()
    {
        var path = AppServices.Dialogs.PickArchive();
        if (path is not null)
        {
            await LoadAsync(path);
        }
    }

    [RelayCommand]
    private async Task Drop(string[]? paths)
    {
        if (paths is not { Length: > 0 })
        {
            return;
        }

        var singleArchive = paths.Length == 1 && File.Exists(paths[0]) && ArchiveFormatInfo.HasArchiveExtension(paths[0]);
        if (!IsOpen || !CanModify)
        {
            // Nothing editable is open: a dropped file is opened as an archive.
            if (paths.Length == 1 && File.Exists(paths[0]))
            {
                await LoadAsync(paths[0]);
            }

            return;
        }

        if (singleArchive)
        {
            var choice = AppServices.Dialogs.Choose("What would you like to do?",
                $"\"{Path.GetFileName(paths[0])}\" is an archive.", MessageKind.Question,
                new DialogButton("Cancel", "cancel", IsCancel: true),
                new DialogButton("Add it to this archive", "add"),
                new DialogButton("Open it", "open", IsAccent: true, IsDefault: true));
            if (choice == "open")
            {
                await LoadAsync(paths[0]);
                return;
            }

            if (choice != "add")
            {
                return;
            }
        }

        await AddPathsAsync(paths);
    }

    [RelayCommand(CanExecute = nameof(IsOpen))]
    private void CloseArchive()
    {
        _contents = null;
        _folders = new Dictionary<string, FolderNode>(StringComparer.Ordinal);
        Password = null;
        ArchivePath = string.Empty;
        CurrentFolder = string.Empty;
        SearchText = string.Empty;
        Items.Clear();
        Breadcrumbs.Clear();
        StatsText = FormatText = SelectionText = string.Empty;
    }

    private bool CanGoUp() => !string.IsNullOrEmpty(CurrentFolder);

    [RelayCommand(CanExecute = nameof(CanGoUp))]
    private void Up()
    {
        SearchText = string.Empty;
        CurrentFolder = ParentOf(CurrentFolder);
    }

    [RelayCommand]
    private void NavigateTo(BreadcrumbItem? crumb)
    {
        if (crumb is null)
        {
            return;
        }

        SearchText = string.Empty;
        CurrentFolder = crumb.Path;
    }

    /// <summary>Double-click / Enter on an item: folders open; files are selected for extraction.</summary>
    [RelayCommand]
    private void OpenItem(ArchiveItemViewModel? item)
    {
        if (item is { IsFolder: true })
        {
            SearchText = string.Empty;
            CurrentFolder = item.FullPath;
        }
    }

    [RelayCommand]
    private void SelectAll() => SelectAllRequested?.Invoke();

    [RelayCommand]
    private void ToggleSortDirection() => SortDescending = !SortDescending;

    /// <summary>Column header click: same column toggles the direction.</summary>
    public void SortBy(SortColumn column)
    {
        if (SortColumn == column)
        {
            SortDescending = !SortDescending;
        }
        else
        {
            SortColumn = column;
            SortDescending = column is SortColumn.Size or SortColumn.Packed or SortColumn.Date;
        }
    }

    // ------------------------------------------------------------ archive commands

    [RelayCommand(CanExecute = nameof(IsOpen))]
    private async Task Refresh() => await LoadAsync(ArchivePath, Password, CurrentFolder);

    [RelayCommand(CanExecute = nameof(IsOpen))]
    private async Task ExtractAll()
    {
        var destination = AskDestination();
        if (destination is null)
        {
            return;
        }

        await AppServices.Workflows.ExtractAsync(ArchivePath, destination, new ExtractOptions
        {
            Password = Password,
            KnownContents = _contents,
            OpenDestinationAfter = AppServices.Settings.Current.OpenDestinationAfterExtraction,
        });
    }

    private bool HasSelection() => SelectedCount > 0;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task ExtractSelected()
    {
        if (_selected.Count == 0)
        {
            return;
        }

        var destination = AskDestination();
        if (destination is null)
        {
            return;
        }

        await AppServices.Workflows.ExtractAsync(ArchivePath, destination, new ExtractOptions
        {
            Password = Password,
            KnownContents = _contents,
            SelectedEntries = _selected.Select(s => s.FullPath).ToList(),
            RelativeRoot = IsSearching ? null : CurrentFolder,
        });
    }

    private string? AskDestination()
    {
        var settings = AppServices.Settings.Current;
        var initial = Directory.Exists(settings.DefaultExtractLocation)
            ? settings.DefaultExtractLocation
            : Path.GetDirectoryName(ArchivePath);
        return AppServices.Dialogs.PickFolder("Choose where to extract the files", initial);
    }

    private bool CanEdit() => IsOpen && CanModify;

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task AddFiles()
    {
        var files = AppServices.Dialogs.PickFiles("Add files to " + ArchiveName);
        if (files.Count > 0)
        {
            await AddPathsAsync(files);
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task AddFolder()
    {
        var folders = AppServices.Dialogs.PickFolders("Add folders to " + ArchiveName);
        if (folders.Count > 0)
        {
            await AddPathsAsync(folders);
        }
    }

    private async Task AddPathsAsync(IReadOnlyList<string> paths)
    {
        if (!CanModify)
        {
            AppServices.Dialogs.ShowMessage("This archive cannot be changed", ReadOnlyReason, MessageKind.Warning);
            return;
        }

        var settings = AppServices.Settings.Current;
        var encryptNew = IsEncrypted;
        var (summary, password) = await AppServices.Workflows.AddAsync(pw => new AddToArchiveRequest
        {
            ArchivePath = ArchivePath,
            SourcePaths = paths,
            Mode = AddMode.AddAndReplace,
            Level = settings.DefaultCompressionLevel,
            Password = pw,
            EncryptNewEntries = encryptNew && pw is not null,
            Encryption = settings.DefaultEncryption,
            TargetFolder = IsSearching ? string.Empty : CurrentFolder,
            PreserveFolderStructure = true,
        }, ArchivePath, Password);

        if (summary is not null)
        {
            Password = password ?? Password;
            await LoadAsync(ArchivePath, Password, CurrentFolder);
        }
    }

    private bool CanDelete() => CanEdit() && SelectedCount > 0;

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private async Task DeleteSelected()
    {
        if (_selected.Count == 0)
        {
            return;
        }

        var description = _selected.Count == 1 ? $"\"{_selected[0].Name}\"" : $"{_selected.Count:N0} items";
        if (!AppServices.Dialogs.Confirm("Delete from archive?",
                $"{description} will be permanently removed from \"{ArchiveName}\". Files on your computer are not affected.",
                "Delete", destructive: true))
        {
            return;
        }

        var (summary, password) = await AppServices.Workflows.DeleteAsync(ArchivePath, _selected.Select(s => s.FullPath).ToList(), Password);
        if (summary is not null)
        {
            Password = password ?? Password;
            await LoadAsync(ArchivePath, Password, CurrentFolder);
        }
    }

    private bool CanRename() => CanEdit() && SelectedCount == 1;

    [RelayCommand(CanExecute = nameof(CanRename))]
    private async Task RenameSelected()
    {
        if (_selected.Count != 1)
        {
            return;
        }

        var item = _selected[0];
        var siblings = new HashSet<string>(Items.Where(i => !ReferenceEquals(i, item)).Select(i => i.Name), StringComparer.OrdinalIgnoreCase);
        var newName = AppServices.Dialogs.AskText("Rename", $"Enter a new name for \"{item.Name}\".", item.Name, "Rename", value =>
        {
            if (!PathSafety.IsValidEntryName(value, out var reason))
            {
                return reason;
            }

            return !IsSearching && siblings.Contains(value) ? $"An item named \"{value}\" already exists here." : null;
        });

        if (newName is null || newName == item.Name)
        {
            return;
        }

        var (summary, password) = await AppServices.Workflows.RenameAsync(ArchivePath, item.FullPath, newName, Password);
        if (summary is not null)
        {
            Password = password ?? Password;
            await LoadAsync(ArchivePath, Password, CurrentFolder);
        }
    }

    [RelayCommand(CanExecute = nameof(IsOpen))]
    private async Task Test() => await AppServices.Workflows.TestAsync(ArchivePath, Password);

    [RelayCommand]
    private void ShowInFolder() => ShellLauncher.ShowInExplorer(ArchivePath);
}

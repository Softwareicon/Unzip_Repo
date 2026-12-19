using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZipMaster.App.Services;
using ZipMaster.App.Views.Dialogs;
using ZipMaster.Core.Models;
using ZipMaster.Core.Services;
using ZipMaster.Core.Utilities;

namespace ZipMaster.App.ViewModels;

/// <summary>"Create Archive": choose files, name, destination, level and password.</summary>
public sealed partial class CreateArchiveViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private CancellationTokenSource _sizeCts = new();
    private bool _nameIsAutomatic = true;
    private bool _settingNameAutomatically;

    public CreateArchiveViewModel(MainViewModel main)
    {
        _main = main;
        var settings = AppServices.Settings.Current;
        _level = settings.DefaultCompressionLevel;
        _format = settings.DefaultArchiveFormat is ArchiveFormat.Zip or ArchiveFormat.TarGz or ArchiveFormat.Tar
            ? settings.DefaultArchiveFormat
            : ArchiveFormat.Zip;
        _encryption = settings.DefaultEncryption;
        _preserveFolderStructure = settings.PreserveFolderStructure;
        Items.CollectionChanged += OnItemsChanged;
    }

    public ObservableCollection<SourceItemViewModel> Items { get; } = new();

    public IReadOnlyList<Option<CompressionLevelOption>> LevelOptions => Options.Levels;
    public IReadOnlyList<Option<ArchiveFormat>> FormatOptions => Options.CreateFormats;
    public IReadOnlyList<Option<ZipEncryptionMethod>> EncryptionOptions => Options.Encryption;
    public IReadOnlyList<Option<AddMode>> AddModeOptions => Options.AddModes;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveSelectedCommand))]
    private SourceItemViewModel? _selectedItem;

    [ObservableProperty] private string _archiveName = string.Empty;
    [ObservableProperty] private string _destinationFolder = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LevelDescription))]
    private CompressionLevelOption _level;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsZip), nameof(Extension), nameof(CanUsePassword))]
    private ArchiveFormat _format;

    [ObservableProperty] private bool _preserveFolderStructure;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PasswordHint))]
    private bool _usePassword;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PasswordHint))]
    private string _password = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PasswordHint))]
    private string _confirmPassword = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EncryptionDescription))]
    private ZipEncryptionMethod _encryption;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUsePassword))]
    private bool _addToExisting;

    [ObservableProperty] private string _existingArchivePath = string.Empty;
    [ObservableProperty] private AddMode _addMode = AddMode.AddAndReplace;
    [ObservableProperty] private string _summaryText = "No items selected";
    [ObservableProperty] private string _validationMessage = string.Empty;
    [ObservableProperty] private string _compressibilityNote = string.Empty;

    public bool IsZip => Format == ArchiveFormat.Zip;
    public bool CanUsePassword => IsZip || AddToExisting;
    public string Extension => ArchiveFormatInfo.CreationExtension(Format);
    public string LevelDescription => Level.Description();
    public string EncryptionDescription => Options.Encryption.First(e => e.Value == Encryption).Description;

    public string PasswordHint
    {
        get
        {
            if (!UsePassword)
            {
                return string.Empty;
            }

            if (Password.Length == 0)
            {
                return "Enter a password.";
            }

            if (ConfirmPassword.Length > 0 && Password != ConfirmPassword)
            {
                return "The passwords do not match.";
            }

            return Password.Length < 8
                ? "Tip: use at least 8 characters with letters, numbers and symbols for a strong password."
                : "Remember this password — files cannot be recovered without it.";
        }
    }

    partial void OnArchiveNameChanged(string value)
    {
        if (!_settingNameAutomatically)
        {
            _nameIsAutomatic = string.IsNullOrWhiteSpace(value);
        }
    }

    partial void OnUsePasswordChanged(bool value)
    {
        if (!value)
        {
            Password = string.Empty;
            ConfirmPassword = string.Empty;
        }
    }

    partial void OnFormatChanged(ArchiveFormat value)
    {
        if (value != ArchiveFormat.Zip && !AddToExisting)
        {
            UsePassword = false;
        }
    }

    public void AddPaths(IEnumerable<string> paths)
    {
        var existing = new HashSet<string>(Items.Select(i => i.Path), StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            if (!(File.Exists(path) || Directory.Exists(path)))
            {
                continue;
            }

            var item = new SourceItemViewModel(path);
            if (existing.Add(item.Path))
            {
                Items.Add(item);
                if (item.IsFolder)
                {
                    _ = CalculateSizeAsync(item);
                }
            }
        }
    }

    private async Task CalculateSizeAsync(SourceItemViewModel item)
    {
        try
        {
            await item.CalculateFolderSizeAsync(_sizeCts.Token);
            UpdateSummary();
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        UpdateSummary();
        CreateCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();

        if (Items.Count > 0)
        {
            var first = Items[0];
            if (string.IsNullOrWhiteSpace(DestinationFolder))
            {
                var configured = AppServices.Settings.Current.DefaultArchiveLocation;
                DestinationFolder = Directory.Exists(configured) ? configured : first.Location;
            }

            if (_nameIsAutomatic)
            {
                _settingNameAutomatically = true;
                var suggested = ArchiveService.SuggestArchivePath(Items.Select(i => i.Path).ToList(), DestinationFolder, ArchiveFormat.Zip);
                ArchiveName = FileNaming.SplitName(Path.GetFileName(suggested)).Stem;
                _settingNameAutomatically = false;
                _nameIsAutomatic = true;
            }
        }

        CompressibilityNote = CompressibilityAdvisor.SummaryFor(Items.Where(i => !i.IsFolder).Select(i => i.Name)) ?? string.Empty;
    }

    private void UpdateSummary()
    {
        if (Items.Count == 0)
        {
            SummaryText = "No items selected";
            return;
        }

        var files = Items.Sum(i => i.FileCount);
        var size = Items.Sum(i => i.Size);
        var folders = Items.Count(i => i.IsFolder);
        SummaryText = $"{Items.Count:N0} item(s) selected · {files:N0} file(s){(folders > 0 ? $" in {folders:N0} folder(s)" : string.Empty)} · {SizeFormatter.Format(size)}";
    }

    [RelayCommand]
    private void AddFiles() => AddPaths(AppServices.Dialogs.PickFiles("Add files to the archive"));

    [RelayCommand]
    private void AddFolder() => AddPaths(AppServices.Dialogs.PickFolders("Add folders to the archive"));

    [RelayCommand]
    private void Drop(string[]? paths)
    {
        if (paths is not null)
        {
            AddPaths(paths);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void RemoveSelected()
    {
        if (SelectedItem is { } item)
        {
            Items.Remove(item);
        }
    }

    private bool HasSelection() => SelectedItem is not null;

    [RelayCommand(CanExecute = nameof(HasItems))]
    private void Clear()
    {
        _sizeCts.Cancel();
        _sizeCts = new CancellationTokenSource();
        Items.Clear();
        _nameIsAutomatic = true;
        _settingNameAutomatically = true;
        ArchiveName = string.Empty;
        _settingNameAutomatically = false;
        ValidationMessage = string.Empty;
    }

    private bool HasItems() => Items.Count > 0;

    [RelayCommand]
    private void BrowseDestination()
    {
        var folder = AppServices.Dialogs.PickFolder("Choose where to save the archive", DestinationFolder);
        if (folder is not null)
        {
            DestinationFolder = folder;
        }
    }

    [RelayCommand]
    private void BrowseExisting()
    {
        var files = AppServices.Dialogs.PickFiles("Choose a ZIP archive", "ZIP archives (*.zip)|*.zip", multiple: false);
        if (files.Count > 0)
        {
            ExistingArchivePath = files[0];
        }
    }

    [RelayCommand(CanExecute = nameof(HasItems))]
    private async Task Create()
    {
        ValidationMessage = string.Empty;
        var sources = Items.Select(i => i.Path).ToList();

        if (UsePassword && CanUsePassword)
        {
            if (Password.Length == 0)
            {
                ValidationMessage = "Enter a password or turn off password protection.";
                return;
            }

            if (Password != ConfirmPassword)
            {
                ValidationMessage = "The passwords do not match.";
                return;
            }
        }

        if (AddToExisting)
        {
            await AddToExistingAsync(sources);
            return;
        }

        var name = FileNaming.SanitizeFileName(ArchiveName);
        if (string.IsNullOrWhiteSpace(ArchiveName) || name == "_")
        {
            ValidationMessage = "Enter a name for the archive.";
            return;
        }

        if (name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^Extension.Length];
        }

        if (string.IsNullOrWhiteSpace(DestinationFolder))
        {
            ValidationMessage = "Choose a destination folder.";
            return;
        }

        string destination;
        try
        {
            Directory.CreateDirectory(DestinationFolder);
            destination = Path.Combine(Path.GetFullPath(DestinationFolder), name + Extension);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            ValidationMessage = "The destination folder cannot be used: " + ex.Message;
            return;
        }

        var overwrite = false;
        if (File.Exists(destination))
        {
            var buttons = new List<DialogButton> { new("Cancel", "cancel", IsCancel: true) };
            if (Format == ArchiveFormat.Zip)
            {
                buttons.Add(new DialogButton("Add to existing", "add"));
            }

            buttons.Add(new DialogButton("Keep both", "keep"));
            buttons.Add(new DialogButton("Replace", "replace", IsAccent: true, IsDefault: true));

            var choice = AppServices.Settings.Current.ConfirmBeforeOverwriting
                ? AppServices.Dialogs.Choose("The archive already exists",
                    $"\"{Path.GetFileName(destination)}\" already exists in this folder. What would you like to do?",
                    MessageKind.Warning, buttons.ToArray())
                : "replace";

            switch (choice)
            {
                case "replace":
                    overwrite = true;
                    break;
                case "keep":
                    destination = FileNaming.GetUniqueFilePath(destination);
                    break;
                case "add":
                    ExistingArchivePath = destination;
                    await AddToExistingAsync(sources);
                    return;
                default:
                    return;
            }
        }

        var request = new CreateArchiveRequest
        {
            SourcePaths = sources,
            DestinationPath = destination,
            Format = Format,
            Level = Level,
            Password = UsePassword && IsZip ? Password : null,
            Encryption = Encryption,
            PreserveFolderStructure = PreserveFolderStructure,
            OverwriteExisting = overwrite,
        };

        await AppServices.Workflows.CreateAsync(request, headless: false);
    }

    private async Task AddToExistingAsync(IReadOnlyList<string> sources)
    {
        var archive = ExistingArchivePath;
        if (string.IsNullOrWhiteSpace(archive) || !File.Exists(archive))
        {
            ValidationMessage = "Choose the existing ZIP archive to add the files to.";
            return;
        }

        if (ArchiveFormatInfo.Detect(archive) != ArchiveFormat.Zip)
        {
            ValidationMessage = "Files can only be added to ZIP archives.";
            return;
        }

        var newPassword = UsePassword ? Password : null;
        await AppServices.Workflows.AddAsync(password => new AddToArchiveRequest
        {
            ArchivePath = archive,
            SourcePaths = sources,
            Mode = AddMode,
            Level = Level,
            Password = password ?? newPassword,
            EncryptNewEntries = UsePassword,
            Encryption = Encryption,
            PreserveFolderStructure = PreserveFolderStructure,
        }, archive, newPassword);
    }
}

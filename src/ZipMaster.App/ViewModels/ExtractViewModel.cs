using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZipMaster.App.Services;
using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.App.ViewModels;

public enum DestinationMode
{
    CurrentFolder,
    NewFolder,
    Custom,
}

/// <summary>"Extract Archive": choose an archive, a destination and how to handle existing files.</summary>
public sealed partial class ExtractViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private ArchiveContents? _contents;

    public ExtractViewModel(MainViewModel main)
    {
        _main = main;
        var settings = AppServices.Settings.Current;
        _overwriteMode = settings.DefaultOverwriteMode;
        _openAfter = settings.OpenDestinationAfterExtraction;
        _preserveFolderStructure = settings.PreserveFolderStructure;
        if (Directory.Exists(settings.DefaultExtractLocation))
        {
            _destinationMode = DestinationMode.Custom;
            _customFolder = settings.DefaultExtractLocation;
        }
        else
        {
            _destinationMode = DestinationMode.NewFolder;
        }
    }

    public IReadOnlyList<Option<OverwriteMode>> OverwriteOptions => Options.Overwrite;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasArchive), nameof(ArchiveName), nameof(EffectiveDestination), nameof(NewFolderLabel), nameof(CurrentFolderLabel))]
    [NotifyCanExecuteChangedFor(nameof(ExtractCommand), nameof(BrowseContentsCommand), nameof(TestCommand))]
    private string _archivePath = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveDestination))]
    private DestinationMode _destinationMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveDestination))]
    private string _customFolder = string.Empty;

    [ObservableProperty] private OverwriteMode _overwriteMode;
    [ObservableProperty] private bool _preserveFolderStructure;
    [ObservableProperty] private bool _openAfter;
    [ObservableProperty] private string _password = string.Empty;
    [ObservableProperty] private bool _isEncrypted;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _formatText = string.Empty;
    [ObservableProperty] private string _contentsText = string.Empty;
    [ObservableProperty] private string _sizeText = string.Empty;
    [ObservableProperty] private string _errorText = string.Empty;

    public bool HasArchive => !string.IsNullOrEmpty(ArchivePath);
    public string ArchiveName => Path.GetFileName(ArchivePath);
    private string ArchiveFolder => HasArchive ? Path.GetDirectoryName(Path.GetFullPath(ArchivePath)) ?? string.Empty : string.Empty;
    private string NewFolderName => HasArchive ? FileNaming.SanitizeFileName(ArchiveFormatInfo.NameWithoutArchiveExtension(ArchivePath)) : "archive name";
    public string NewFolderLabel => $"Extract to a new folder \"{NewFolderName}\"";
    public string CurrentFolderLabel => "Extract here (same folder as the archive)";

    public string EffectiveDestination => DestinationMode switch
    {
        DestinationMode.CurrentFolder => ArchiveFolder,
        DestinationMode.NewFolder => HasArchive ? Path.Combine(ArchiveFolder, NewFolderName) : string.Empty,
        _ => CustomFolder,
    };

    public async Task LoadArchiveAsync(string path)
    {
        ArchivePath = path;
        Password = string.Empty;
        ErrorText = string.Empty;
        FormatText = ContentsText = SizeText = string.Empty;
        IsEncrypted = false;
        _contents = null;
        IsLoading = true;
        try
        {
            var (contents, password) = await AppServices.Workflows.OpenAsync(path);
            if (contents is null)
            {
                ErrorText = "The archive could not be read.";
                return;
            }

            _contents = contents;
            Password = password ?? string.Empty;
            IsEncrypted = contents.HasEncryptedEntries || password is not null;
            FormatText = contents.FormatDisplayName + (contents.HasEncryptedEntries ? " · password protected" : string.Empty);
            ContentsText = $"{contents.FileCount:N0} file(s), {contents.FolderCount:N0} folder(s)";
            SizeText = contents.SizesKnown
                ? $"{SizeFormatter.Format(contents.TotalSize)} uncompressed · {SizeFormatter.Format(contents.ArchiveFileSize)} archive"
                : $"{SizeFormatter.Format(contents.ArchiveFileSize)} archive";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task BrowseArchive()
    {
        var path = AppServices.Dialogs.PickArchive("Choose an archive to extract");
        if (path is not null)
        {
            await LoadArchiveAsync(path);
        }
    }

    [RelayCommand]
    private async Task Drop(string[]? paths)
    {
        if (paths is { Length: > 0 } && File.Exists(paths[0]))
        {
            await LoadArchiveAsync(paths[0]);
        }
    }

    [RelayCommand]
    private void BrowseDestination()
    {
        var folder = AppServices.Dialogs.PickFolder("Choose where to extract the files", CustomFolder);
        if (folder is not null)
        {
            CustomFolder = folder;
            DestinationMode = DestinationMode.Custom;
        }
    }

    private bool CanUseArchive() => HasArchive && File.Exists(ArchivePath);

    [RelayCommand(CanExecute = nameof(CanUseArchive))]
    private async Task Extract()
    {
        var destination = EffectiveDestination;
        if (string.IsNullOrWhiteSpace(destination))
        {
            ErrorText = "Choose a destination folder.";
            return;
        }

        ErrorText = string.Empty;
        if (DestinationMode == DestinationMode.NewFolder && File.Exists(destination))
        {
            destination = FileNaming.GetUniqueDirectoryPath(destination);
        }

        await AppServices.Workflows.ExtractAsync(ArchivePath, destination, new ExtractOptions
        {
            Password = string.IsNullOrEmpty(Password) ? null : Password,
            OverwriteMode = OverwriteMode,
            PreserveFolderStructure = PreserveFolderStructure,
            OpenDestinationAfter = OpenAfter,
            KnownContents = _contents,
        });
    }

    [RelayCommand(CanExecute = nameof(CanUseArchive))]
    private async Task BrowseContents() => await _main.OpenArchiveAsync(ArchivePath);

    [RelayCommand(CanExecute = nameof(CanUseArchive))]
    private async Task Test() =>
        await AppServices.Workflows.TestAsync(ArchivePath, string.IsNullOrEmpty(Password) ? null : Password);
}

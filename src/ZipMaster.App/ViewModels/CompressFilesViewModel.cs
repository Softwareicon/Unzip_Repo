using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZipMaster.App.Services;
using ZipMaster.Core.Models;
using ZipMaster.Core.Services;
using ZipMaster.Core.Utilities;

namespace ZipMaster.App.ViewModels;

public sealed record EntryResultRow(string Name, string Original, string Compressed, string Saved, string Note, bool AlreadyCompressed);

/// <summary>
/// "Compress Files": quick compression with an analysis of how well each file type compresses
/// and a detailed size report afterwards.
/// </summary>
public sealed partial class CompressFilesViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private CancellationTokenSource _sizeCts = new();

    public CompressFilesViewModel(MainViewModel main)
    {
        _main = main;
        _level = AppServices.Settings.Current.DefaultCompressionLevel;
        Items.CollectionChanged += (_, _) => OnItemsChanged();
    }

    public ObservableCollection<SourceItemViewModel> Items { get; } = new();
    public ObservableCollection<EntryResultRow> Results { get; } = new();
    public IReadOnlyList<Option<CompressionLevelOption>> LevelOptions => Options.Levels;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveSelectedCommand))]
    private SourceItemViewModel? _selectedItem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LevelDescription))]
    private CompressionLevelOption _level;

    [ObservableProperty] private bool _saveNextToFiles = true;
    [ObservableProperty] private string _customFolder = string.Empty;
    [ObservableProperty] private string _advisory = string.Empty;
    [ObservableProperty] private string _summaryText = "No files selected";

    [ObservableProperty] private bool _hasResult;
    [ObservableProperty] private string _resultArchive = string.Empty;
    [ObservableProperty] private string _originalText = string.Empty;
    [ObservableProperty] private string _compressedText = string.Empty;
    [ObservableProperty] private string _savedText = string.Empty;
    [ObservableProperty] private string _percentText = string.Empty;
    [ObservableProperty] private string _ratioText = string.Empty;
    [ObservableProperty] private string _timeText = string.Empty;
    [ObservableProperty] private string _resultExplanation = string.Empty;
    [ObservableProperty] private double _savedFraction;

    public string LevelDescription => Level.Description();

    public void AddPaths(IEnumerable<string> paths)
    {
        var existing = new HashSet<string>(Items.Select(i => i.Path), StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths.Where(p => File.Exists(p) || Directory.Exists(p)))
        {
            var item = new SourceItemViewModel(path);
            if (existing.Add(item.Path))
            {
                Items.Add(item);
                if (item.IsFolder)
                {
                    _ = CalculateAsync(item);
                }
            }
        }
    }

    private async Task CalculateAsync(SourceItemViewModel item)
    {
        try
        {
            await item.CalculateFolderSizeAsync(_sizeCts.Token);
            OnItemsChanged();
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void OnItemsChanged()
    {
        CompressCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
        Advisory = CompressibilityAdvisor.SummaryFor(Items.Where(i => !i.IsFolder).Select(i => i.Name)) ?? string.Empty;
        SummaryText = Items.Count == 0
            ? "No files selected"
            : $"{Items.Count:N0} item(s) · {Items.Sum(i => i.FileCount):N0} file(s) · {SizeFormatter.Format(Items.Sum(i => i.Size))}";
    }

    [RelayCommand]
    private void AddFiles()
    {
        AddPaths(AppServices.Dialogs.PickFiles("Choose files to compress"));
    }

    [RelayCommand]
    private void AddFolder()
    {
        AddPaths(AppServices.Dialogs.PickFolders("Choose folders to compress"));
    }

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
        HasResult = false;
        Results.Clear();
    }

    private bool HasItems() => Items.Count > 0;

    [RelayCommand]
    private void BrowseFolder()
    {
        var folder = AppServices.Dialogs.PickFolder("Choose where to save the archive", CustomFolder);
        if (folder is not null)
        {
            CustomFolder = folder;
            SaveNextToFiles = false;
        }
    }

    [RelayCommand(CanExecute = nameof(HasItems))]
    private async Task Compress()
    {
        var sources = Items.Select(i => i.Path).ToList();
        string? folder = SaveNextToFiles ? null : CustomFolder;
        if (!SaveNextToFiles && (string.IsNullOrWhiteSpace(CustomFolder) || !Directory.Exists(CustomFolder)))
        {
            AppServices.Dialogs.ShowMessage("Choose a folder", "Select the folder where the compressed archive should be saved.",
                Views.Dialogs.MessageKind.Warning);
            return;
        }

        var destination = ArchiveService.SuggestArchivePath(sources, folder);
        var summary = await AppServices.Workflows.CreateAsync(new CreateArchiveRequest
        {
            SourcePaths = sources,
            DestinationPath = destination,
            Level = Level,
            PreserveFolderStructure = true,
            CollectEntryResults = true,
        }, headless: false, kind: OperationKind.Compress);

        if (summary is { Succeeded: true })
        {
            ShowResult(summary);
        }
    }

    private void ShowResult(OperationSummary summary)
    {
        var culture = CultureInfo.CurrentCulture;
        ResultArchive = summary.ArchivePath ?? string.Empty;
        OriginalText = SizeFormatter.Format(summary.OriginalBytes);
        CompressedText = SizeFormatter.Format(summary.CompressedBytes);
        SavedText = summary.SpaceSaved >= 0 ? SizeFormatter.Format(summary.SpaceSaved) : "0 B";
        PercentText = summary.SavingsPercent.ToString("0.#", culture) + "%";
        RatioText = summary.CompressionRatio > 0 ? summary.CompressionRatio.ToString("0.00", culture) + " : 1" : "—";
        TimeText = SizeFormatter.FormatDuration(summary.Duration);
        SavedFraction = Math.Clamp(summary.SavingsPercent / 100.0, 0, 1);
        ResultExplanation = summary.SpaceSaved < 0
            ? $"The archive is {SizeFormatter.Format(-summary.SpaceSaved)} larger than the original files because they were already compressed and ZIP adds a small amount of information for each file. Your files were packaged safely and were not changed."
            : summary.SavingsPercent < 5
                ? "These files were already compressed, so ZIP could not make them much smaller. They were packaged safely and were not changed."
                : $"The archive is {summary.SavingsPercent.ToString("0", culture)}% smaller than the original files. Original files were not modified.";

        Results.Clear();
        foreach (var entry in summary.EntryResults.OrderByDescending(e => e.OriginalSize))
        {
            Results.Add(new EntryResultRow(
                entry.Name,
                SizeFormatter.Format(entry.OriginalSize),
                SizeFormatter.Format(entry.CompressedSize),
                entry.SavedPercent.ToString("0.#", culture) + "%",
                entry.AlreadyCompressed ? "Already compressed" : entry.Category,
                entry.AlreadyCompressed));
        }

        HasResult = true;
    }

    [RelayCommand]
    private void ShowArchive() => ShellLauncher.ShowInExplorer(ResultArchive);

    [RelayCommand]
    private async Task OpenArchive()
    {
        if (File.Exists(ResultArchive))
        {
            await _main.OpenArchiveAsync(ResultArchive);
        }
    }

    [RelayCommand]
    private void CloseResult() => HasResult = false;
}

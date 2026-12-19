using System.IO;
using System.Windows;
using ZipMaster.App.ViewModels;
using ZipMaster.App.Views.Dialogs;
using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.App.Services;

/// <summary>Options for an extraction started from the UI or from Explorer.</summary>
public sealed class ExtractOptions
{
    public IReadOnlyCollection<string>? SelectedEntries { get; init; }
    public string? RelativeRoot { get; init; }
    public bool PreserveFolderStructure { get; init; } = true;
    public OverwriteMode? OverwriteMode { get; init; }
    public string? Password { get; init; }
    public bool? OpenDestinationAfter { get; init; }
    public bool Headless { get; init; }
    public ArchiveContents? KnownContents { get; init; }
}

/// <summary>
/// High-level flows shared by the pages and by Explorer integration: they ask for passwords when
/// needed, show the progress window, and record the result in the history.
/// </summary>
public sealed class ArchiveWorkflows
{
    /// <summary>Reads an archive's contents, asking for a password if its file list is encrypted.</summary>
    public async Task<(ArchiveContents? Contents, string? Password)> OpenAsync(string archivePath, string? password = null)
    {
        var failed = false;
        while (true)
        {
            try
            {
                var contents = await AppServices.Archives.ListAsync(archivePath, password);
                AppServices.History.AddRecentArchive(contents.ArchivePath, contents.Format);
                return (contents, password);
            }
            catch (Exception ex) when (ex is PasswordRequiredException or WrongPasswordException)
            {
                failed = ex is WrongPasswordException || failed;
                password = AppServices.Dialogs.AskPassword(archivePath, failed);
                if (password is null)
                {
                    return (null, null);
                }

                failed = true;
            }
            catch (Exception ex)
            {
                AppServices.Dialogs.ShowError(ex, "The archive could not be opened");
                return (null, null);
            }
        }
    }

    public async Task<OperationSummary?> CreateAsync(CreateArchiveRequest request, bool headless, OperationKind kind = OperationKind.Create)
    {
        var title = kind == OperationKind.Compress ? "Compressing files" : "Creating archive";
        var outcome = await AppServices.Runner.RunAsync(title, Path.GetFileName(request.DestinationPath),
            (progress, ct) => AppServices.Archives.CreateAsync(request, progress, ct),
            (vm, summary) => vm.ShowSummary(summary),
            summary => headless && summary.Status == OperationStatus.Success);

        if (outcome.Result is { } created)
        {
            created.Kind = kind;
        }

        return Record(outcome, kind, request.DestinationPath, request.Format);
    }

    public async Task<OperationSummary?> ExtractAsync(string archivePath, string destination, ExtractOptions options)
    {
        var settings = AppServices.Settings.Current;
        var mode = options.OverwriteMode ?? settings.DefaultOverwriteMode;
        var password = options.Password;
        var contents = options.KnownContents;

        if (mode == OverwriteMode.Overwrite && settings.ConfirmBeforeOverwriting)
        {
            try
            {
                contents ??= await AppServices.Archives.ListAsync(archivePath, password);
                var conflicts = Core.Services.ArchiveService.CountExtractionConflicts(contents, new ExtractRequest
                {
                    ArchivePath = archivePath,
                    DestinationDirectory = destination,
                    SelectedEntries = options.SelectedEntries,
                    RelativeRoot = options.RelativeRoot,
                    PreserveFolderStructure = options.PreserveFolderStructure,
                });

                if (conflicts > 0)
                {
                    var answer = AppServices.Dialogs.Choose("Replace existing files?",
                        $"{conflicts:N0} file(s) already exist in \"{destination}\".",
                        MessageKind.Warning,
                        new DialogButton("Cancel", "cancel", IsCancel: true),
                        new DialogButton("Keep both", "keep"),
                        new DialogButton("Skip existing", "skip"),
                        new DialogButton("Replace", "replace", IsAccent: true, IsDefault: true));
                    switch (answer)
                    {
                        case "replace":
                            break;
                        case "skip":
                            mode = OverwriteMode.Skip;
                            break;
                        case "keep":
                            mode = OverwriteMode.KeepBoth;
                            break;
                        default:
                            return null;
                    }
                }
            }
            catch (Exception)
            {
                // Listing failed (for example an encrypted file list); the extraction below reports the problem.
            }
        }

        var failed = false;
        while (true)
        {
            var currentPassword = password;
            var request = new ExtractRequest
            {
                ArchivePath = archivePath,
                DestinationDirectory = destination,
                Password = currentPassword,
                SelectedEntries = options.SelectedEntries,
                RelativeRoot = options.RelativeRoot,
                PreserveFolderStructure = options.PreserveFolderStructure,
                OverwriteMode = mode,
                ConflictResolver = conflict => Application.Current.Dispatcher.Invoke(() => AppServices.Dialogs.AskConflict(conflict)),
            };

            var outcome = await AppServices.Runner.RunAsync("Extracting", Path.GetFileName(archivePath),
                (progress, ct) => AppServices.Archives.ExtractAsync(request, progress, ct),
                (vm, summary) => vm.ShowSummary(summary),
                summary => options.Headless && summary.Status == OperationStatus.Success);

            if (outcome.NeedsPassword)
            {
                failed |= outcome.Error is WrongPasswordException;
                password = AppServices.Dialogs.AskPassword(archivePath, failed);
                if (password is null)
                {
                    return null;
                }

                failed = true;
                continue;
            }

            var summary = Record(outcome, OperationKind.Extract, archivePath, ArchiveFormatInfo.Detect(archivePath));
            if (summary is { Succeeded: true } && (options.OpenDestinationAfter ?? settings.OpenDestinationAfterExtraction))
            {
                ShellLauncher.OpenFolder(destination);
            }

            return summary;
        }
    }

    public async Task<(OperationSummary? Summary, string? Password)> AddAsync(Func<string?, AddToArchiveRequest> requestFactory,
        string archivePath, string? password)
    {
        var (outcome, finalPassword) = await RunWithPasswordAsync(archivePath, password, "Adding files",
            (pw, progress, ct) => AppServices.Archives.AddAsync(requestFactory(pw), progress, ct),
            (vm, summary) => vm.ShowSummary(summary));
        return (Record(outcome, OperationKind.Add, archivePath, ArchiveFormat.Zip), finalPassword);
    }

    public async Task<(OperationSummary? Summary, string? Password)> DeleteAsync(string archivePath, IReadOnlyCollection<string> entries,
        string? password)
    {
        var (outcome, finalPassword) = await RunWithPasswordAsync(archivePath, password, "Deleting items",
            (pw, progress, ct) => AppServices.Archives.DeleteAsync(archivePath, entries, pw, progress, ct),
            (vm, summary) => vm.ShowSummary(summary), autoClose: _ => true);
        return (Record(outcome, OperationKind.Delete, archivePath, ArchiveFormat.Zip), finalPassword);
    }

    public async Task<(OperationSummary? Summary, string? Password)> RenameAsync(string archivePath, string entryPath, string newName,
        string? password)
    {
        var (outcome, finalPassword) = await RunWithPasswordAsync(archivePath, password, "Renaming",
            (pw, progress, ct) => AppServices.Archives.RenameAsync(archivePath, entryPath, newName, pw, progress, ct),
            (vm, summary) => vm.ShowSummary(summary), autoClose: _ => true);
        return (Record(outcome, OperationKind.Rename, archivePath, ArchiveFormat.Zip), finalPassword);
    }

    public async Task<IntegrityReport?> TestAsync(string archivePath, string? password)
    {
        var (outcome, _) = await RunWithPasswordAsync(archivePath, password, "Testing archive",
            (pw, progress, ct) => AppServices.Archives.TestAsync(archivePath, pw, progress, ct),
            (vm, report) => vm.ShowIntegrity(report));

        if (outcome.Result is { } report)
        {
            AppServices.History.RecordTest(report);
        }
        else if (outcome.Error is { } error)
        {
            AppServices.History.RecordFailure(OperationKind.Test, archivePath, error.Message, cancelled: false);
        }

        return outcome.Result;
    }

    // ------------------------------------------------------------------ Explorer integration

    public async Task AddToZipFromShellAsync(IReadOnlyList<string> paths)
    {
        var existing = paths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
        if (existing.Count == 0)
        {
            AppServices.Dialogs.ShowMessage("Nothing to compress", "The selected items could not be found.", MessageKind.Warning);
            return;
        }

        var settings = AppServices.Settings.Current;
        var destination = Core.Services.ArchiveService.SuggestArchivePath(existing);
        await CreateAsync(new CreateArchiveRequest
        {
            SourcePaths = existing,
            DestinationPath = destination,
            Format = ArchiveFormat.Zip,
            Level = settings.DefaultCompressionLevel,
            PreserveFolderStructure = settings.PreserveFolderStructure,
        }, headless: true);
    }

    public async Task ExtractFromShellAsync(IReadOnlyList<string> archives, bool toNewFolder)
    {
        foreach (var archive in archives.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(archive))!;
            var destination = folder;
            if (toNewFolder)
            {
                destination = Path.Combine(folder, FileNaming.SanitizeFileName(ArchiveFormatInfo.NameWithoutArchiveExtension(archive)));
                if (File.Exists(destination))
                {
                    destination = FileNaming.GetUniqueDirectoryPath(destination);
                }
            }

            await ExtractAsync(archive, destination, new ExtractOptions { Headless = true });
        }
    }

    // ------------------------------------------------------------------ helpers

    private static async Task<(OperationOutcome<T> Outcome, string? Password)> RunWithPasswordAsync<T>(
        string archivePath,
        string? password,
        string title,
        Func<string?, IProgress<OperationProgress>, CancellationToken, Task<T>> work,
        Action<ProgressViewModel, T> showResult,
        Func<T, bool>? autoClose = null)
        where T : class
    {
        var failed = false;
        while (true)
        {
            var currentPassword = password;
            var outcome = await AppServices.Runner.RunAsync(title, Path.GetFileName(archivePath),
                (progress, ct) => work(currentPassword, progress, ct), showResult, autoClose);
            if (!outcome.NeedsPassword)
            {
                return (outcome, password);
            }

            failed |= outcome.Error is WrongPasswordException;
            password = AppServices.Dialogs.AskPassword(archivePath, failed);
            if (password is null)
            {
                return (new OperationOutcome<T> { Cancelled = true }, null);
            }

            failed = true;
        }
    }

    private static OperationSummary? Record(OperationOutcome<OperationSummary> outcome, OperationKind kind, string archivePath,
        ArchiveFormat format)
    {
        var history = AppServices.History;
        if (outcome.Result is { } summary)
        {
            history.Record(summary);
            if (summary.Succeeded && File.Exists(archivePath))
            {
                history.AddRecentArchive(archivePath, format);
            }

            return summary;
        }

        if (outcome.Error is { } error)
        {
            history.RecordFailure(kind, archivePath, error.Message, cancelled: false);
        }
        else if (outcome.Cancelled)
        {
            history.RecordFailure(kind, archivePath, "Cancelled by the user", cancelled: true);
        }

        return null;
    }
}

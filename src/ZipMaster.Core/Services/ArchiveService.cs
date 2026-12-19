using ZipMaster.Core.Archives;
using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Services;

/// <summary>
/// Public entry point of the ZIPMASTER engine. Every operation runs on a background thread,
/// reports progress through <see cref="IProgress{T}"/> and can be cancelled.
/// </summary>
public sealed class ArchiveService
{
    public Task<OperationSummary> CreateAsync(CreateArchiveRequest request, IProgress<OperationProgress>? progress = null,
        CancellationToken ct = default) =>
        Run("Creating archive", progress, tracker => ArchiveCreator.Create(request, tracker, ct), ct);

    public Task<OperationSummary> ExtractAsync(ExtractRequest request, IProgress<OperationProgress>? progress = null,
        CancellationToken ct = default) =>
        Run("Extracting", progress, tracker => ArchiveExtractor.Extract(request, tracker, ct), ct);

    public Task<OperationSummary> AddAsync(AddToArchiveRequest request, IProgress<OperationProgress>? progress = null,
        CancellationToken ct = default) =>
        Run("Adding files", progress, tracker => ZipEditor.Add(request, tracker, ct), ct);

    public Task<OperationSummary> DeleteAsync(string archivePath, IReadOnlyCollection<string> entryPaths, string? password = null,
        IProgress<OperationProgress>? progress = null, CancellationToken ct = default) =>
        Run("Deleting", progress, tracker => ZipEditor.Delete(archivePath, password, entryPaths, tracker, ct), ct);

    public Task<OperationSummary> RenameAsync(string archivePath, string entryPath, string newName, string? password = null,
        IProgress<OperationProgress>? progress = null, CancellationToken ct = default) =>
        Run("Renaming", progress, tracker => ZipEditor.Rename(archivePath, password, entryPath, newName, tracker, ct), ct);

    public Task<IntegrityReport> TestAsync(string archivePath, string? password = null, IProgress<OperationProgress>? progress = null,
        CancellationToken ct = default) =>
        Run("Testing archive", progress, tracker => ArchiveTester.Test(archivePath, password, tracker, ct), ct);

    /// <summary>Reads the list of entries in an archive.</summary>
    public Task<ArchiveContents> ListAsync(string archivePath, string? password = null, CancellationToken ct = default) =>
        Task.Run(() => List(archivePath, password, ct), ct);

    public ArchiveContents List(string archivePath, string? password = null, CancellationToken ct = default)
    {
        archivePath = Path.GetFullPath(archivePath);
        using var source = ArchiveSource.Open(archivePath, password);
        var entries = source.GetEntries(ct);
        return new ArchiveContents
        {
            ArchivePath = archivePath,
            Format = source.Format,
            Entries = entries,
            ArchiveFileSize = source.ArchiveLength,
            IsSolid = source.IsSolid,
            SizesKnown = entries.All(e => e.IsDirectory || e.Size >= 0),
        };
    }

    /// <summary>Number of files that already exist at the extraction destination.</summary>
    public static int CountExtractionConflicts(ArchiveContents contents, ExtractRequest request) =>
        ArchiveExtractor.CountConflicts(contents.Entries, request);

    /// <summary>
    /// Suggests the archive path for "Add to ZIP": "Report.zip" for one item,
    /// or "&lt;parent folder&gt;.zip" for several items. Never returns an existing file.
    /// </summary>
    public static string SuggestArchivePath(IReadOnlyList<string> sources, string? destinationFolder = null,
        ArchiveFormat format = ArchiveFormat.Zip)
    {
        if (sources.Count == 0)
        {
            throw new ArgumentException("At least one source is required.", nameof(sources));
        }

        var first = Path.GetFullPath(sources[0]).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var parent = Path.GetDirectoryName(first) ?? first;
        string baseName;
        if (sources.Count == 1)
        {
            baseName = Directory.Exists(first) ? new DirectoryInfo(first).Name : Path.GetFileNameWithoutExtension(first);
        }
        else
        {
            baseName = new DirectoryInfo(parent).Name;
        }

        baseName = FileNaming.SanitizeFileName(baseName.TrimEnd(':', '\\', '/'));
        if (string.IsNullOrWhiteSpace(baseName) || baseName == "_")
        {
            baseName = "Archive";
        }

        var folder = string.IsNullOrWhiteSpace(destinationFolder) ? parent : destinationFolder;
        return FileNaming.GetUniqueFilePath(Path.Combine(folder, baseName + ArchiveFormatInfo.CreationExtension(format)));
    }

    private static Task<T> Run<T>(string operation, IProgress<OperationProgress>? progress, Func<ProgressTracker, T> work,
        CancellationToken ct) =>
        Task.Run(() =>
        {
            var tracker = new ProgressTracker(operation, progress);
            try
            {
                return work(tracker);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                AppLog.Error(ex, operation);
                throw;
            }
        }, ct);
}

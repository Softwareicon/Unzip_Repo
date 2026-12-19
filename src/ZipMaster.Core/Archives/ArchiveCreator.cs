using System.Formats.Tar;
using System.IO.Compression;
using ZipMaster.Core.Models;
using ZipMaster.Core.Services;
using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Archives;

/// <summary>
/// Creates new archives. Source files are only ever opened for reading — they are never modified.
/// The archive is written to a temporary file first and moved into place only when complete, so a
/// cancelled or failed operation never leaves a half-written archive behind.
/// </summary>
internal static class ArchiveCreator
{
    public static OperationSummary Create(CreateArchiveRequest request, ProgressTracker tracker, CancellationToken ct)
    {
        if (request.SourcePaths.Count == 0)
        {
            throw new ZipMasterException("Select at least one file or folder to add to the archive.");
        }

        if (request.Format is not (ArchiveFormat.Zip or ArchiveFormat.Tar or ArchiveFormat.TarGz))
        {
            throw new UnsupportedArchiveException(
                $"ZIPMASTER cannot create {ArchiveFormatInfo.DisplayName(request.Format)} archives. Choose ZIP, TAR or TAR.GZ.");
        }

        if (!string.IsNullOrEmpty(request.Password) && request.Format != ArchiveFormat.Zip)
        {
            throw new UnsupportedArchiveException("Password protection is only available for ZIP archives.");
        }

        var destination = Path.GetFullPath(request.DestinationPath);
        var destinationFolder = Path.GetDirectoryName(destination)
                                ?? throw new ZipMasterException("The destination folder is not valid.");

        if (File.Exists(destination) && !request.OverwriteExisting)
        {
            throw new ZipMasterException($"\"{Path.GetFileName(destination)}\" already exists. Choose another name or allow it to be replaced.");
        }

        if (Directory.Exists(destination))
        {
            throw new ZipMasterException($"A folder named \"{Path.GetFileName(destination)}\" already exists at the destination.");
        }

        tracker.Operation = "Scanning files";
        tracker.ReportNow();
        var plan = SourcePlanner.Build(request.SourcePaths, request.PreserveFolderStructure,
            new[] { destination }, string.Empty, null, ct);

        if (plan.Items.Count == 0)
        {
            throw new ZipMasterException("None of the selected files or folders could be found.");
        }

        var summary = new OperationSummary
        {
            Kind = OperationKind.Create,
            Title = "Archive created",
            ArchivePath = destination,
            DestinationPath = destinationFolder,
            TotalFiles = plan.FileCount,
            FolderCount = plan.FolderCount,
        };
        foreach (var warning in plan.Warnings)
        {
            summary.AddWarning(warning);
        }

        Directory.CreateDirectory(destinationFolder);
        var minimumSpace = request.Level == CompressionLevelOption.Store ? plan.TotalBytes : plan.TotalBytes / 20;
        IoErrors.EnsureFreeSpace(destinationFolder, minimumSpace);

        tracker.Operation = "Compressing";
        tracker.TotalFiles = plan.FileCount;
        tracker.TotalBytes = plan.TotalBytes;
        tracker.ReportNow();

        var tempPath = destination + ".zmtmp-" + Guid.NewGuid().ToString("N")[..8];
        long skippedBytes;
        try
        {
            using (var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, StreamCopy.BufferSize))
            {
                skippedBytes = request.Format == ArchiveFormat.Zip
                    ? WriteZip(output, plan, request, tracker, summary, ct)
                    : WriteTar(output, plan, request, tracker, summary, ct);

                output.Flush(flushToDisk: true);
            }

            ct.ThrowIfCancellationRequested();
            File.Move(tempPath, destination, request.OverwriteExisting);
        }
        catch (Exception ex)
        {
            TryDelete(tempPath);
            if (ex is IOException io && IoErrors.IsDiskFull(io))
            {
                throw new InsufficientStorageException(
                    "The disk became full while the archive was being written. Nothing was saved.\n\nFree up some space or choose another destination.", ex);
            }

            throw;
        }

        // Skipped (locked) files are not in the archive, so they do not count as original size.
        summary.OriginalBytes = plan.TotalBytes - skippedBytes;
        summary.CompressedBytes = new FileInfo(destination).Length;
        summary.Duration = tracker.Elapsed;
        if (summary.SkippedFiles > 0)
        {
            summary.Title = "Archive created with warnings";
        }

        tracker.ReportNow();
        return summary;
    }

    private static long WriteZip(Stream output, SourcePlan plan, CreateArchiveRequest request, ProgressTracker tracker,
        OperationSummary summary, CancellationToken ct)
    {
        var zip = ZipWriterHelper.CreateOutput(output, request.Level);
        var completed = false;
        try
        {
            var skippedBytes = WriteZipEntries(zip, plan, request, tracker, summary, ct);
            zip.Finish();
            completed = true;
            return skippedBytes;
        }
        finally
        {
            if (completed)
            {
                zip.Dispose();
            }
            else
            {
                ZipWriterHelper.Abandon(zip);
            }
        }
    }

    private static long WriteZipEntries(ICSharpCode.SharpZipLib.Zip.ZipOutputStream zip, SourcePlan plan, CreateArchiveRequest request, ProgressTracker tracker,
        OperationSummary summary, CancellationToken ct)
    {
        var store = request.Level == CompressionLevelOption.Store;
        long skippedBytes = 0;

        foreach (var item in plan.Items)
        {
            ct.ThrowIfCancellationRequested();
            if (item.IsDirectory)
            {
                ZipWriterHelper.WriteDirectory(zip, item.EntryName, item.LastWriteTime);
                continue;
            }

            tracker.BeginFile(item.EntryName);
            FileStream source;
            try
            {
                source = ZipWriterHelper.OpenSource(item.SourcePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                summary.SkippedFiles++;
                skippedBytes += item.Size;
                summary.AddWarning("Skipped: " + IoErrors.Describe(ex, item.SourcePath));
                tracker.SkipFile(item.Size);
                continue;
            }

            long compressed;
            using (source)
            {
                compressed = ZipWriterHelper.WriteFile(zip, item.EntryName, source, source.Length, item.LastWriteTime,
                    store, request.Password, request.Encryption, tracker, ct);
            }

            summary.ProcessedFiles++;
            if (request.CollectEntryResults)
            {
                var info = CompressibilityAdvisor.Analyze(item.EntryName);
                summary.EntryResults.Add(new EntryCompressionResult
                {
                    Name = item.EntryName,
                    OriginalSize = item.Size,
                    CompressedSize = compressed,
                    Category = info.Category,
                    AlreadyCompressed = info.AlreadyCompressed,
                });
            }

            tracker.CompleteFile();
        }

        return skippedBytes;
    }

    private static long WriteTar(Stream output, SourcePlan plan, CreateArchiveRequest request, ProgressTracker tracker,
        OperationSummary summary, CancellationToken ct)
    {
        Stream target = request.Format == ArchiveFormat.TarGz
            ? new GZipStream(output, request.Level.ToSystemLevel(), leaveOpen: true)
            : output;
        long skippedBytes = 0;

        try
        {
            using var tar = new TarWriter(target, TarEntryFormat.Pax, leaveOpen: true);
            foreach (var item in plan.Items)
            {
                ct.ThrowIfCancellationRequested();
                if (item.IsDirectory)
                {
                    var dirEntry = new PaxTarEntry(TarEntryType.Directory, item.EntryName.TrimEnd('/') + "/")
                    {
                        ModificationTime = new DateTimeOffset(item.LastWriteTime),
                    };
                    tar.WriteEntry(dirEntry);
                    continue;
                }

                tracker.BeginFile(item.EntryName);
                FileStream source;
                try
                {
                    source = ZipWriterHelper.OpenSource(item.SourcePath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    summary.SkippedFiles++;
                    skippedBytes += item.Size;
                    summary.AddWarning("Skipped: " + IoErrors.Describe(ex, item.SourcePath));
                    tracker.SkipFile(item.Size);
                    continue;
                }

                using (var data = new ProgressReadStream(source, tracker, ct))
                {
                    var entry = new PaxTarEntry(TarEntryType.RegularFile, item.EntryName)
                    {
                        ModificationTime = new DateTimeOffset(item.LastWriteTime),
                        DataStream = data,
                    };
                    tar.WriteEntry(entry);
                }

                summary.ProcessedFiles++;
                tracker.CompleteFile();
            }
        }
        finally
        {
            if (!ReferenceEquals(target, output))
            {
                target.Dispose();
            }
        }

        return skippedBytes;
    }

    internal static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

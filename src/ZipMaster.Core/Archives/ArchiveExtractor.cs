using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Archives;

/// <summary>
/// Extracts archives safely:
/// every path is validated (no "..", no absolute paths, no links), files are written to a temporary
/// name and renamed only after their CRC has been verified, and existing files are never overwritten
/// without the user's choice. Extracted files are never opened or executed.
/// </summary>
internal static class ArchiveExtractor
{
    public static OperationSummary Extract(ExtractRequest request, ProgressTracker tracker, CancellationToken ct)
    {
        var archivePath = Path.GetFullPath(request.ArchivePath);
        var destination = Path.GetFullPath(request.DestinationDirectory);
        var passwordSupplied = !string.IsNullOrEmpty(request.Password);
        var selection = new EntrySelection(request.SelectedEntries);
        var relativeRoot = PathSafety.NormalizeEntryPath(request.RelativeRoot);

        var summary = new OperationSummary
        {
            Kind = OperationKind.Extract,
            Title = "Extraction complete",
            ArchivePath = archivePath,
            DestinationPath = destination,
        };

        tracker.Operation = "Reading archive";
        tracker.ReportNow();

        using var source = ArchiveSource.Open(archivePath, request.Password);
        var anyEncrypted = false;

        if (source.KnowsEntriesUpFront)
        {
            var entries = source.GetEntries(ct);
            var selected = entries.Where(e => selection.Matches(e.Path)).ToList();
            if (selection.IsActive && selected.Count == 0)
            {
                throw new ZipMasterException("None of the selected items were found in the archive.");
            }

            anyEncrypted = selected.Any(e => e.IsEncrypted);
            if (anyEncrypted && !passwordSupplied)
            {
                throw new PasswordRequiredException(archivePath);
            }

            var files = selected.Where(e => !e.IsDirectory && e.LinkTarget is null).ToList();
            tracker.TotalFiles = files.Count;
            tracker.TotalBytes = files.Where(e => e.Size > 0).Sum(e => e.Size);
            Directory.CreateDirectory(destination);
            IoErrors.EnsureFreeSpace(destination, tracker.TotalBytes);
        }
        else
        {
            tracker.TotalBytes = source.ArchiveLength;
            tracker.ExternalPosition = source.PositionProvider;
            Directory.CreateDirectory(destination);
        }

        tracker.Operation = "Extracting";
        tracker.ReportNow();

        ConflictDecision? applyToAll = null;
        var fileTimes = new List<(string Path, DateTime Time)>();

        void HandleEntry(ArchiveEntryInfo info, Func<Stream> open)
        {
            ct.ThrowIfCancellationRequested();
            var relative = MakeRelative(info, relativeRoot, request.PreserveFolderStructure);
            if (relative is null)
            {
                return;
            }

            if (PathSafety.IsUnsafeArchiveKey(info.RawKey, out var keyReason))
            {
                summary.BlockedEntries++;
                summary.AddWarning($"Blocked unsafe {(info.IsDirectory ? "folder" : "entry")} \"{info.RawKey}\": {keyReason}.");
                if (!info.IsDirectory)
                {
                    tracker.SkipFile(info.Size);
                }

                return;
            }

            if (info.IsDirectory)
            {
                if (PathSafety.TryGetSafeDestination(destination, relative, out var folder, out var folderReason))
                {
                    if (!File.Exists(folder))
                    {
                        Directory.CreateDirectory(folder);
                        summary.FolderCount++;
                    }
                }
                else
                {
                    summary.BlockedEntries++;
                    summary.AddWarning($"Blocked unsafe folder \"{info.RawKey}\": {folderReason}.");
                }

                return;
            }

            if (info.LinkTarget is not null)
            {
                summary.SkippedFiles++;
                summary.AddWarning($"Skipped link \"{info.Path}\" → \"{info.LinkTarget}\". Links are never extracted for safety.");
                tracker.SkipFile(info.Size);
                return;
            }

            if (!PathSafety.TryGetSafeDestination(destination, relative, out var target, out var reason))
            {
                summary.BlockedEntries++;
                summary.AddWarning($"Blocked unsafe entry \"{info.RawKey}\": {reason}.");
                tracker.SkipFile(info.Size);
                return;
            }

            tracker.BeginFile(info.Path);
            var overwrite = false;
            if (Directory.Exists(target))
            {
                target = FileNaming.GetUniqueFilePath(target);
            }
            else if (File.Exists(target))
            {
                var decision = ResolveConflict(info, target, request, ref applyToAll);
                switch (decision)
                {
                    case ConflictDecision.Skip:
                        summary.SkippedFiles++;
                        tracker.SkipFile(info.Size);
                        return;
                    case ConflictDecision.KeepBoth:
                        target = FileNaming.GetUniqueFilePath(target);
                        break;
                    case ConflictDecision.Overwrite:
                        overwrite = true;
                        break;
                    default:
                        throw new OperationCanceledException("Extraction was cancelled by the user.");
                }
            }

            var tempPath = FileNaming.GetUniqueFilePath(target + ".zmpart");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                long written;
                var crc = info.Crc != 0 ? new Crc32() : null;
                using (var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, StreamCopy.BufferSize))
                using (var input = open())
                {
                    written = StreamCopy.Copy(input, output, tracker, ct, crc);
                }

                if (crc is not null && crc.Value != (uint)info.Crc)
                {
                    throw new EntryReadException(new InvalidDataException("CRC check failed: the extracted data does not match the checksum stored in the archive."));
                }

                // TAR headers inside .tar.gz/.bz2/.xz also store the size, so a truncated stream is caught here.
                if (info.Size >= 0 && written != info.Size)
                {
                    throw new EntryReadException(new InvalidDataException($"Size mismatch: expected {info.Size:N0} bytes but got {written:N0}."));
                }

                if (overwrite && File.Exists(target))
                {
                    var attributes = File.GetAttributes(target);
                    if ((attributes & FileAttributes.ReadOnly) != 0)
                    {
                        File.SetAttributes(target, attributes & ~FileAttributes.ReadOnly);
                    }
                }

                File.Move(tempPath, target, overwrite);
                if (info.Modified is { } modified)
                {
                    fileTimes.Add((target, modified));
                }

                summary.ProcessedFiles++;
                summary.OriginalBytes += written;
                summary.CompressedBytes += Math.Max(0, info.CompressedSize);
                tracker.CompleteFile();
            }
            catch (EntryReadException ex)
            {
                ArchiveCreator.TryDelete(tempPath);
                var classified = ArchiveErrors.Classify(ex, archivePath, info.IsEncrypted, passwordSupplied);
                if (classified is WrongPasswordException or PasswordRequiredException || !source.KnowsEntriesUpFront)
                {
                    // A wrong password affects every encrypted entry, and a broken compressed stream
                    // cannot be read past the damaged point, so stop here.
                    throw classified;
                }

                summary.FailedFiles++;
                summary.AddWarning($"Could not extract \"{info.Path}\": the data is damaged ({ex.InnerException?.Message ?? ex.Message}).");
                tracker.SkipFile(0);
            }
            catch (IOException ex) when (IoErrors.IsDiskFull(ex))
            {
                ArchiveCreator.TryDelete(tempPath);
                throw new InsufficientStorageException(
                    "The disk became full during extraction. Free up some space or choose another destination.", ex);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // Destination problems (file locked, access denied, path too long) affect only this file.
                ArchiveCreator.TryDelete(tempPath);
                summary.FailedFiles++;
                summary.AddWarning("Not extracted: " + IoErrors.Describe(ex, target));
                tracker.SkipFile(0);
            }
            catch
            {
                ArchiveCreator.TryDelete(tempPath);
                throw;
            }
        }

        try
        {
            source.ProcessEntries(e => selection.Matches(e.Path), HandleEntry, ct);
        }
        catch (Exception ex) when (ex is not ZipMasterException and not OperationCanceledException)
        {
            throw ArchiveErrors.Classify(ex, archivePath, anyEncrypted, passwordSupplied);
        }

        foreach (var (path, time) in fileTimes)
        {
            try
            {
                File.SetLastWriteTime(path, time);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Timestamps are cosmetic; ignore failures.
            }
        }

        summary.TotalFiles = summary.ProcessedFiles + summary.SkippedFiles + summary.FailedFiles + summary.BlockedEntries;
        summary.Duration = tracker.Elapsed;
        if (summary.FailedFiles > 0 || summary.BlockedEntries > 0)
        {
            summary.Title = summary.ProcessedFiles > 0 ? "Extraction finished with problems" : "Nothing could be extracted";
            summary.Status = summary.ProcessedFiles > 0 ? OperationStatus.CompletedWithWarnings : OperationStatus.Failed;
        }
        else if (summary.SkippedFiles > 0)
        {
            summary.Title = "Extraction complete (some files skipped)";
        }

        tracker.ReportNow();
        return summary;
    }

    private static string? MakeRelative(ArchiveEntryInfo info, string relativeRoot, bool preserveStructure)
    {
        var path = info.Path;
        if (relativeRoot.Length > 0)
        {
            if (path.Equals(relativeRoot, StringComparison.Ordinal))
            {
                return null;
            }

            if (path.StartsWith(relativeRoot + "/", StringComparison.Ordinal))
            {
                path = path[(relativeRoot.Length + 1)..];
            }
        }

        if (!preserveStructure)
        {
            return info.IsDirectory ? null : info.Name;
        }

        return path;
    }

    private static ConflictDecision ResolveConflict(ArchiveEntryInfo info, string target, ExtractRequest request,
        ref ConflictDecision? applyToAll)
    {
        if (applyToAll is { } remembered)
        {
            return remembered;
        }

        switch (request.OverwriteMode)
        {
            case OverwriteMode.Overwrite:
                return ConflictDecision.Overwrite;
            case OverwriteMode.Skip:
                return ConflictDecision.Skip;
            case OverwriteMode.KeepBoth:
                return ConflictDecision.KeepBoth;
        }

        if (request.ConflictResolver is null)
        {
            // Never overwrite silently when nobody can be asked.
            return ConflictDecision.KeepBoth;
        }

        var existing = new FileInfo(target);
        var resolution = request.ConflictResolver(new FileConflict
        {
            EntryPath = info.Path,
            ExistingPath = target,
            ExistingSize = existing.Length,
            ExistingModified = existing.LastWriteTime,
            NewSize = info.Size,
            NewModified = info.Modified,
        });

        if (resolution.ApplyToAll && resolution.Decision != ConflictDecision.Cancel)
        {
            applyToAll = resolution.Decision;
        }

        return resolution.Decision;
    }

    /// <summary>Counts files that would conflict with existing files (used to confirm overwriting).</summary>
    public static int CountConflicts(IReadOnlyList<ArchiveEntryInfo> entries, ExtractRequest request)
    {
        var destination = Path.GetFullPath(request.DestinationDirectory);
        if (!Directory.Exists(destination))
        {
            return 0;
        }

        var selection = new EntrySelection(request.SelectedEntries);
        var relativeRoot = PathSafety.NormalizeEntryPath(request.RelativeRoot);
        var count = 0;
        foreach (var entry in entries)
        {
            if (entry.IsDirectory || !selection.Matches(entry.Path))
            {
                continue;
            }

            var relative = MakeRelative(entry, relativeRoot, request.PreserveFolderStructure);
            if (relative is not null && !PathSafety.IsUnsafeArchiveKey(entry.RawKey, out _) &&
                PathSafety.TryGetSafeDestination(destination, relative, out var target, out _) &&
                File.Exists(target))
            {
                count++;
            }
        }

        return count;
    }
}

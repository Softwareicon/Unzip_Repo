using ICSharpCode.SharpZipLib.Zip;
using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Archives;

/// <summary>
/// Modifies existing ZIP archives (add, update, delete, rename). Every change is written to a new
/// temporary archive which replaces the original only after it was completed successfully, so the
/// original archive is never left damaged.
/// </summary>
internal static class ZipEditor
{
    // ---------------------------------------------------------------- Delete

    public static OperationSummary Delete(string archivePath, string? password, IReadOnlyCollection<string> entryPaths,
        ProgressTracker tracker, CancellationToken ct)
    {
        archivePath = Path.GetFullPath(archivePath);
        EnsureZip(archivePath);
        var selection = new EntrySelection(entryPaths);
        if (!selection.IsActive)
        {
            throw new ZipMasterException("Select at least one item to delete.");
        }

        tracker.Operation = "Deleting";
        tracker.ReportNow();

        var summary = new OperationSummary
        {
            Kind = OperationKind.Delete,
            Title = "Items deleted",
            ArchivePath = archivePath,
            DestinationPath = Path.GetDirectoryName(archivePath),
        };

        var sizeBefore = new FileInfo(archivePath).Length;

        // Fast path: SharpZipLib removes entries and copies all other entries byte-for-byte
        // (no recompression, encrypted entries stay intact without a password).
        try
        {
            if (TryDeleteInPlace(archivePath, selection, summary, ct))
            {
                summary.CompressedBytes = new FileInfo(archivePath).Length;
                summary.OriginalBytes = sizeBefore;
                summary.Duration = tracker.Elapsed;
                return summary;
            }
        }
        catch (Exception ex) when (ex is ZipException or InvalidOperationException or NotSupportedException)
        {
            // Fall back to rebuilding the archive below.
        }

        summary.ProcessedFiles = 0;
        Rebuild(archivePath, password,
            e => selection.Matches(e.Path) ? null : e.Path,
            null, false, ZipEncryptionMethod.Aes256, CompressionLevelOption.Normal, tracker, summary, ct,
            onDropped: e =>
            {
                if (!e.IsDirectory)
                {
                    summary.ProcessedFiles++;
                }
            });

        summary.CompressedBytes = new FileInfo(archivePath).Length;
        summary.OriginalBytes = sizeBefore;
        summary.Duration = tracker.Elapsed;
        return summary;
    }

    private static bool TryDeleteInPlace(string archivePath, EntrySelection selection, OperationSummary summary, CancellationToken ct)
    {
        using var zip = new ZipFile(archivePath);
        var toDelete = new List<ZipEntry>();
        foreach (ZipEntry entry in zip)
        {
            ct.ThrowIfCancellationRequested();
            if (selection.Matches(PathSafety.NormalizeEntryPath(entry.Name)))
            {
                toDelete.Add(entry);
            }
        }

        if (toDelete.Count == 0)
        {
            return false;
        }

        zip.BeginUpdate();
        foreach (var entry in toDelete)
        {
            zip.Delete(entry);
        }

        ct.ThrowIfCancellationRequested();
        zip.CommitUpdate();
        summary.ProcessedFiles = toDelete.Count(e => !e.IsDirectory);
        return true;
    }

    // ---------------------------------------------------------------- Rename

    public static OperationSummary Rename(string archivePath, string? password, string entryPath, string newName,
        ProgressTracker tracker, CancellationToken ct)
    {
        archivePath = Path.GetFullPath(archivePath);
        EnsureZip(archivePath);
        newName = newName.Trim();
        if (!PathSafety.IsValidEntryName(newName, out var reason))
        {
            throw new ZipMasterException(reason);
        }

        var oldPath = PathSafety.NormalizeEntryPath(entryPath);
        var slash = oldPath.LastIndexOf('/');
        var parent = slash >= 0 ? oldPath[..slash] : string.Empty;
        var newPath = parent.Length > 0 ? parent + "/" + newName : newName;

        if (oldPath.Equals(newPath, StringComparison.Ordinal))
        {
            return new OperationSummary { Kind = OperationKind.Rename, Title = "Nothing to rename", ArchivePath = archivePath };
        }

        List<ArchiveEntryInfo> entries;
        using (var source = ArchiveSource.Open(archivePath, password))
        {
            entries = source.GetEntries(ct).ToList();
        }

        bool Affected(string path) => path.Equals(oldPath, StringComparison.Ordinal) ||
                                      path.StartsWith(oldPath + "/", StringComparison.Ordinal);

        if (!entries.Any(e => Affected(e.Path)))
        {
            throw new ZipMasterException($"\"{oldPath}\" was not found in the archive.");
        }

        var caseOnlyChange = oldPath.Equals(newPath, StringComparison.OrdinalIgnoreCase);
        if (!caseOnlyChange && entries.Any(e => e.Path.Equals(newPath, StringComparison.OrdinalIgnoreCase) ||
                                                e.Path.StartsWith(newPath + "/", StringComparison.OrdinalIgnoreCase)))
        {
            throw new ZipMasterException($"An item named \"{newName}\" already exists in this folder.");
        }

        var summary = new OperationSummary
        {
            Kind = OperationKind.Rename,
            Title = "Item renamed",
            ArchivePath = archivePath,
            DestinationPath = Path.GetDirectoryName(archivePath),
        };

        tracker.Operation = "Renaming";
        Rebuild(archivePath, password,
            e => Affected(e.Path) ? newPath + e.Path[oldPath.Length..] : e.Path,
            null, false, ZipEncryptionMethod.Aes256, CompressionLevelOption.Normal, tracker, summary, ct);

        summary.ProcessedFiles = entries.Count(e => !e.IsDirectory && Affected(e.Path));
        summary.CompressedBytes = new FileInfo(archivePath).Length;
        summary.Duration = tracker.Elapsed;
        return summary;
    }

    // ---------------------------------------------------------------- Add / Update

    public static OperationSummary Add(AddToArchiveRequest request, ProgressTracker tracker, CancellationToken ct)
    {
        var archivePath = Path.GetFullPath(request.ArchivePath);
        if (!File.Exists(archivePath))
        {
            // Adding to an archive that does not exist yet simply creates it.
            return ArchiveCreator.Create(new CreateArchiveRequest
            {
                SourcePaths = request.SourcePaths,
                DestinationPath = archivePath,
                Format = ArchiveFormat.Zip,
                Level = request.Level,
                Password = request.EncryptNewEntries ? request.Password : null,
                Encryption = request.Encryption,
                PreserveFolderStructure = request.PreserveFolderStructure,
            }, tracker, ct);
        }

        EnsureZip(archivePath);
        tracker.Operation = "Scanning files";
        tracker.ReportNow();

        List<ArchiveEntryInfo> entries;
        using (var source = ArchiveSource.Open(archivePath, request.Password))
        {
            entries = source.GetEntries(ct).ToList();
        }

        var existing = new Dictionary<string, ArchiveEntryInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            existing.TryAdd(entry.Path, entry);
        }

        var plan = SourcePlanner.Build(request.SourcePaths, request.PreserveFolderStructure, new[] { archivePath },
            request.TargetFolder, null, ct);

        var summary = new OperationSummary
        {
            Kind = OperationKind.Add,
            Title = request.Mode == AddMode.UpdateNewerOnly ? "Archive updated" : "Files added",
            ArchivePath = archivePath,
            DestinationPath = Path.GetDirectoryName(archivePath),
        };
        foreach (var warning in plan.Warnings)
        {
            summary.AddWarning(warning);
        }

        var additions = new SourcePlan();
        var replaced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var upToDate = 0;
        foreach (var item in plan.Items)
        {
            var name = item.EntryName.TrimEnd('/');
            if (existing.TryGetValue(name, out var current))
            {
                if (item.IsDirectory || current.IsDirectory)
                {
                    continue;
                }

                // ZIP timestamps have a 2-second resolution.
                if (request.Mode == AddMode.UpdateNewerOnly && current.Modified is { } stored &&
                    item.LastWriteTime <= stored.AddSeconds(2))
                {
                    upToDate++;
                    continue;
                }

                replaced.Add(current.Path);
            }

            additions.Items.Add(item);
        }

        if (additions.FileCount == 0 && additions.FolderCount == 0)
        {
            summary.Title = "Archive is already up to date";
            summary.SkippedFiles = upToDate;
            summary.TotalFiles = plan.FileCount;
            summary.CompressedBytes = new FileInfo(archivePath).Length;
            summary.Duration = tracker.Elapsed;
            return summary;
        }

        var encryptNew = request.EncryptNewEntries && !string.IsNullOrEmpty(request.Password);
        Rebuild(archivePath, request.Password, e => replaced.Contains(e.Path) ? null : e.Path,
            additions, encryptNew, request.Encryption, request.Level, tracker, summary, ct);

        summary.TotalFiles = plan.FileCount;
        summary.SkippedFiles += upToDate;
        summary.OriginalBytes = additions.Items.Where(i => !i.IsDirectory).Sum(i => i.Size);
        summary.CompressedBytes = new FileInfo(archivePath).Length;
        summary.Duration = tracker.Elapsed;
        if (replaced.Count > 0)
        {
            summary.Title += $" ({replaced.Count} replaced)";
        }

        return summary;
    }

    // ---------------------------------------------------------------- Rebuild engine

    /// <summary>
    /// Writes a new archive containing the existing entries (renamed or dropped by <paramref name="map"/>)
    /// plus <paramref name="additions"/>, then atomically replaces the original.
    /// </summary>
    private static void Rebuild(
        string archivePath,
        string? password,
        Func<ArchiveEntryInfo, string?> map,
        SourcePlan? additions,
        bool encryptAdditions,
        ZipEncryptionMethod encryption,
        CompressionLevelOption level,
        ProgressTracker tracker,
        OperationSummary summary,
        CancellationToken ct,
        Action<ArchiveEntryInfo>? onDropped = null)
    {
        var passwordSupplied = !string.IsNullOrEmpty(password);
        var tempPath = archivePath + ".zmtmp-" + Guid.NewGuid().ToString("N")[..8];
        try
        {
            using (var source = ArchiveSource.Open(archivePath, password))
            {
                if (source.Format != ArchiveFormat.Zip)
                {
                    throw new ArchiveReadOnlyException(source.Format);
                }

                var entries = source.GetEntries(ct);
                var kept = entries.Where(e => map(e) is not null).ToList();
                if (onDropped is not null)
                {
                    foreach (var dropped in entries.Where(e => map(e) is null))
                    {
                        onDropped(dropped);
                    }
                }

                var anyEncrypted = kept.Any(e => e.IsEncrypted);
                if (anyEncrypted && !passwordSupplied)
                {
                    throw new PasswordRequiredException(archivePath);
                }

                var keptFiles = kept.Where(e => !e.IsDirectory).ToList();
                tracker.TotalFiles = keptFiles.Count + (additions?.FileCount ?? 0);
                tracker.TotalBytes = keptFiles.Where(e => e.Size > 0).Sum(e => e.Size) + (additions?.TotalBytes ?? 0);
                tracker.Operation = "Updating archive";
                tracker.ReportNow();

                IoErrors.EnsureFreeSpace(Path.GetDirectoryName(archivePath)!, source.ArchiveLength / 2);

                using var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, StreamCopy.BufferSize);
                var zip = ZipWriterHelper.CreateOutput(output, level);
                var completed = false;
                try
                {
                    var writtenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    try
                    {
                        source.ProcessEntries(e => map(e) is not null, (info, open) =>
                        {
                            ct.ThrowIfCancellationRequested();
                            var newName = map(info)!;
                            if (info.IsDirectory)
                            {
                                if (writtenNames.Add(newName + "/"))
                                {
                                    ZipWriterHelper.WriteDirectory(zip, newName, info.Modified ?? DateTime.Now);
                                }

                                return;
                            }

                            tracker.BeginFile(newName);
                            var crc = info.Crc != 0 ? new Crc32() : null;
                            using (var input = open())
                            {
                                // Encrypted entries are re-encrypted with AES-256 using the same password.
                                ZipWriterHelper.WriteFile(zip, newName, input, info.Size, info.Modified ?? DateTime.Now,
                                    level == CompressionLevelOption.Store || info.IsStored,
                                    info.IsEncrypted ? password : null, ZipEncryptionMethod.Aes256, tracker, ct, crc);
                            }

                            if (crc is not null && crc.Value != (uint)info.Crc)
                            {
                                throw new CorruptArchiveException(archivePath,
                                    $"\"{info.Path}\" is damaged (CRC check failed). The archive was not changed.");
                            }

                            writtenNames.Add(newName);
                            tracker.CompleteFile();
                        }, ct);
                    }
                    catch (Exception ex) when (ex is not ZipMasterException and not OperationCanceledException)
                    {
                        throw ArchiveErrors.Classify(ex, archivePath, anyEncrypted, passwordSupplied);
                    }

                    if (additions is not null)
                    {
                        WriteAdditions(zip, additions, level, encryptAdditions ? password : null, encryption, tracker, summary, writtenNames, ct);
                    }

                    zip.Finish();
                    completed = true;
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

                output.Flush(flushToDisk: true);
            }

            ct.ThrowIfCancellationRequested();
            File.Move(tempPath, archivePath, overwrite: true);
        }
        catch (Exception ex)
        {
            ArchiveCreator.TryDelete(tempPath);
            if (ex is IOException io && IoErrors.IsDiskFull(io))
            {
                throw new InsufficientStorageException(
                    "The disk became full while the archive was being updated. The original archive was not changed.", ex);
            }

            throw;
        }
    }

    private static void WriteAdditions(ZipOutputStream zip, SourcePlan additions, CompressionLevelOption level,
        string? password, ZipEncryptionMethod encryption, ProgressTracker tracker, OperationSummary summary,
        HashSet<string> writtenNames, CancellationToken ct)
    {
        foreach (var item in additions.Items)
        {
            ct.ThrowIfCancellationRequested();
            if (item.IsDirectory)
            {
                if (writtenNames.Add(item.EntryName.TrimEnd('/') + "/"))
                {
                    ZipWriterHelper.WriteDirectory(zip, item.EntryName, item.LastWriteTime);
                }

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
                summary.AddWarning("Skipped: " + IoErrors.Describe(ex, item.SourcePath));
                tracker.SkipFile(item.Size);
                continue;
            }

            using (source)
            {
                ZipWriterHelper.WriteFile(zip, item.EntryName, source, source.Length, item.LastWriteTime,
                    level == CompressionLevelOption.Store, password, encryption, tracker, ct);
            }

            writtenNames.Add(item.EntryName);
            summary.ProcessedFiles++;
            tracker.CompleteFile();
        }
    }

    private static void EnsureZip(string archivePath)
    {
        if (!File.Exists(archivePath))
        {
            throw new ZipMasterException($"The archive \"{archivePath}\" was not found.");
        }

        var format = ArchiveFormatInfo.Detect(archivePath);
        if (format != ArchiveFormat.Zip)
        {
            throw new ArchiveReadOnlyException(format);
        }

        var attributes = File.GetAttributes(archivePath);
        if ((attributes & FileAttributes.ReadOnly) != 0)
        {
            throw new ZipMasterException($"\"{Path.GetFileName(archivePath)}\" is read-only and cannot be modified.");
        }
    }
}

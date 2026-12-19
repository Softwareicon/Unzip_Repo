using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Archives;

/// <summary>
/// Tests an archive by decompressing every entry in memory (nothing is written to disk) and comparing
/// the result with the CRC-32 checksum stored in the archive.
/// </summary>
internal static class ArchiveTester
{
    public static IntegrityReport Test(string archivePath, string? password, ProgressTracker tracker, CancellationToken ct)
    {
        archivePath = Path.GetFullPath(archivePath);
        var passwordSupplied = !string.IsNullOrEmpty(password);
        tracker.Operation = "Reading archive";
        tracker.ReportNow();

        using var source = ArchiveSource.Open(archivePath, password);
        var report = new IntegrityReport { ArchivePath = archivePath, Format = source.Format };
        var anyEncrypted = false;

        if (source.KnowsEntriesUpFront)
        {
            var entries = source.GetEntries(ct);
            anyEncrypted = entries.Any(e => e.IsEncrypted);
            if (anyEncrypted && !passwordSupplied)
            {
                throw new PasswordRequiredException(archivePath);
            }

            var files = entries.Where(e => !e.IsDirectory && e.LinkTarget is null).ToList();
            tracker.TotalFiles = files.Count;
            tracker.TotalBytes = files.Where(e => e.Size > 0).Sum(e => e.Size);
        }
        else
        {
            tracker.TotalBytes = source.ArchiveLength;
            tracker.ExternalPosition = source.PositionProvider;
        }

        tracker.Operation = "Testing";
        tracker.ReportNow();

        try
        {
            source.ProcessEntries(_ => true, (info, open) =>
            {
                if (info.IsDirectory || info.LinkTarget is not null)
                {
                    return;
                }

                ct.ThrowIfCancellationRequested();
                tracker.BeginFile(info.Path);
                report.TestedEntries++;
                try
                {
                    var crc = info.Crc != 0 ? new Crc32() : null;
                    long length;
                    using (var input = open())
                    {
                        length = StreamCopy.Copy(input, Stream.Null, tracker, ct, crc);
                    }

                    report.TestedBytes += length;
                    if (crc is not null && crc.Value != (uint)info.Crc)
                    {
                        report.Problems.Add($"{info.Path}: CRC check failed (expected {info.Crc:X8}, got {crc.Value:X8}).");
                    }
                    else if (source.KnowsEntriesUpFront && info.Size >= 0 && length != info.Size)
                    {
                        report.Problems.Add($"{info.Path}: size mismatch (expected {info.Size:N0} bytes, got {length:N0}).");
                    }
                    else
                    {
                        report.PassedEntries++;
                        if (crc is null && length > 0)
                        {
                            report.UnverifiableEntries++;
                        }
                    }
                }
                catch (EntryReadException ex)
                {
                    var classified = ArchiveErrors.Classify(ex, archivePath, info.IsEncrypted, passwordSupplied);
                    if (classified is WrongPasswordException or PasswordRequiredException)
                    {
                        throw classified;
                    }

                    report.Problems.Add($"{info.Path}: {ex.InnerException?.Message ?? ex.Message}");
                    if (!source.KnowsEntriesUpFront)
                    {
                        throw classified;
                    }
                }

                tracker.CompleteFile();
            }, ct);
        }
        catch (Exception ex) when (ex is CorruptArchiveException or UnsupportedArchiveException)
        {
            report.Problems.Add(ex.Message);
        }
        catch (Exception ex) when (ex is not ZipMasterException and not OperationCanceledException)
        {
            var classified = ArchiveErrors.Classify(ex, archivePath, anyEncrypted, passwordSupplied);
            if (classified is WrongPasswordException or PasswordRequiredException)
            {
                throw classified;
            }

            report.Problems.Add(classified.Message);
        }

        report.Duration = tracker.Elapsed;
        tracker.ReportNow();
        return report;
    }
}

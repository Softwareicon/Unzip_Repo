using ZipMaster.Core.Models;

namespace ZipMaster.Core.Persistence;

/// <summary>Recent archives, recent extractions, operation history and lifetime statistics.</summary>
public sealed class HistoryService
{
    public const int MaxRecentItems = 25;
    public const int MaxOperations = 500;

    private readonly JsonFileStore<HistoryData> _store;
    private readonly Func<bool> _rememberRecent;
    private readonly object _gate = new();
    private HistoryData _data;

    public HistoryService(string dataFolder, Func<bool>? rememberRecent = null)
    {
        _store = new JsonFileStore<HistoryData>(Path.Combine(dataFolder, "history.json"));
        _rememberRecent = rememberRecent ?? (() => true);
        _data = _store.Load();
    }

    public event EventHandler? Changed;

    public IReadOnlyList<RecentArchive> RecentArchives
    {
        get
        {
            lock (_gate)
            {
                return _data.RecentArchives.ToList();
            }
        }
    }

    public IReadOnlyList<ExtractionRecord> RecentExtractions
    {
        get
        {
            lock (_gate)
            {
                return _data.RecentExtractions.ToList();
            }
        }
    }

    public IReadOnlyList<OperationRecord> Operations
    {
        get
        {
            lock (_gate)
            {
                return _data.Operations.ToList();
            }
        }
    }

    public AppStatistics Statistics
    {
        get
        {
            lock (_gate)
            {
                var s = _data.Statistics;
                return new AppStatistics
                {
                    ArchivesCreated = s.ArchivesCreated,
                    ArchivesExtracted = s.ArchivesExtracted,
                    FilesCompressed = s.FilesCompressed,
                    FilesExtracted = s.FilesExtracted,
                    TotalOriginalBytes = s.TotalOriginalBytes,
                    TotalCompressedBytes = s.TotalCompressedBytes,
                };
            }
        }
    }

    public void AddRecentArchive(string path, ArchiveFormat format)
    {
        if (!_rememberRecent())
        {
            return;
        }

        lock (_gate)
        {
            _data.RecentArchives.RemoveAll(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase));
            long size = 0;
            try
            {
                size = File.Exists(path) ? new FileInfo(path).Length : 0;
            }
            catch (IOException)
            {
            }

            _data.RecentArchives.Insert(0, new RecentArchive { Path = path, Format = format, SizeBytes = size, LastUsed = DateTime.Now });
            Trim(_data.RecentArchives, MaxRecentItems);
        }

        Persist();
    }

    public void RemoveRecentArchive(string path)
    {
        lock (_gate)
        {
            _data.RecentArchives.RemoveAll(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase));
        }

        Persist();
    }

    public void RemoveRecentExtraction(ExtractionRecord record)
    {
        lock (_gate)
        {
            _data.RecentExtractions.RemoveAll(r => r.When == record.When &&
                                                   string.Equals(r.Destination, record.Destination, StringComparison.OrdinalIgnoreCase));
        }

        Persist();
    }

    /// <summary>Records a finished operation and updates statistics.</summary>
    public void Record(OperationSummary summary)
    {
        lock (_gate)
        {
            var record = new OperationRecord
            {
                When = DateTime.Now,
                Kind = summary.Kind,
                Status = summary.Status,
                ArchivePath = summary.ArchivePath ?? string.Empty,
                FileCount = summary.ProcessedFiles,
                OriginalBytes = summary.OriginalBytes,
                CompressedBytes = summary.CompressedBytes,
                DurationSeconds = summary.Duration.TotalSeconds,
                Message = summary.ErrorMessage ?? summary.Title,
            };
            _data.Operations.Insert(0, record);
            Trim(_data.Operations, MaxOperations);

            if (summary.Succeeded)
            {
                var stats = _data.Statistics;
                switch (summary.Kind)
                {
                    case OperationKind.Create:
                    case OperationKind.Compress:
                        stats.ArchivesCreated++;
                        stats.FilesCompressed += summary.ProcessedFiles;
                        stats.TotalOriginalBytes += summary.OriginalBytes;
                        stats.TotalCompressedBytes += summary.CompressedBytes;
                        break;
                    case OperationKind.Add:
                        stats.FilesCompressed += summary.ProcessedFiles;
                        break;
                    case OperationKind.Extract:
                        stats.ArchivesExtracted++;
                        stats.FilesExtracted += summary.ProcessedFiles;
                        if (_rememberRecent() && !string.IsNullOrEmpty(summary.DestinationPath))
                        {
                            _data.RecentExtractions.Insert(0, new ExtractionRecord
                            {
                                ArchivePath = summary.ArchivePath ?? string.Empty,
                                Destination = summary.DestinationPath,
                                FileCount = summary.ProcessedFiles,
                                Bytes = summary.OriginalBytes,
                                When = DateTime.Now,
                            });
                            Trim(_data.RecentExtractions, MaxRecentItems);
                        }

                        break;
                }
            }
        }

        Persist();
    }

    public void RecordTest(IntegrityReport report)
    {
        lock (_gate)
        {
            _data.Operations.Insert(0, new OperationRecord
            {
                When = DateTime.Now,
                Kind = OperationKind.Test,
                Status = report.IsHealthy ? OperationStatus.Success : OperationStatus.Failed,
                ArchivePath = report.ArchivePath,
                FileCount = report.TestedEntries,
                OriginalBytes = report.TestedBytes,
                DurationSeconds = report.Duration.TotalSeconds,
                Message = report.IsHealthy ? "No errors found" : $"{report.Problems.Count} problem(s) found",
            });
            Trim(_data.Operations, MaxOperations);
        }

        Persist();
    }

    public void RecordFailure(OperationKind kind, string archivePath, string message, bool cancelled)
    {
        lock (_gate)
        {
            _data.Operations.Insert(0, new OperationRecord
            {
                When = DateTime.Now,
                Kind = kind,
                Status = cancelled ? OperationStatus.Cancelled : OperationStatus.Failed,
                ArchivePath = archivePath,
                Message = message,
            });
            Trim(_data.Operations, MaxOperations);
        }

        Persist();
    }

    public void ClearHistory(bool includeStatistics)
    {
        lock (_gate)
        {
            _data.RecentArchives.Clear();
            _data.RecentExtractions.Clear();
            _data.Operations.Clear();
            if (includeStatistics)
            {
                _data.Statistics = new AppStatistics();
            }
        }

        Persist();
    }

    private void Persist()
    {
        HistoryData snapshot;
        lock (_gate)
        {
            snapshot = new HistoryData
            {
                RecentArchives = _data.RecentArchives.ToList(),
                RecentExtractions = _data.RecentExtractions.ToList(),
                Operations = _data.Operations.ToList(),
                Statistics = _data.Statistics,
            };
        }

        _store.Save(snapshot);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static void Trim<T>(List<T> list, int max)
    {
        if (list.Count > max)
        {
            list.RemoveRange(max, list.Count - max);
        }
    }
}

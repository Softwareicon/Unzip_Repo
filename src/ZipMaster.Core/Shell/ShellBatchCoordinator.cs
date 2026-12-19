using System.IO.Pipes;
using System.Text;
using ZipMaster.Core.Services;

namespace ZipMaster.Core.Shell;

/// <summary>
/// When several files are selected in Explorer, Windows starts ZIPMASTER once per file. The first
/// process becomes the "leader" and collects the paths sent by the others through a named pipe, so a
/// multi-selection produces one archive (or one extraction batch) instead of many.
/// </summary>
public static class ShellBatchCoordinator
{
    /// <summary>How long the leader waits for more paths after the last one arrived.</summary>
    public static TimeSpan QuietPeriod { get; set; } = TimeSpan.FromMilliseconds(700);

    /// <summary>
    /// Returns all collected paths when this process is the leader, or null when the paths were handed
    /// to another ZIPMASTER process (this process should then exit).
    /// </summary>
    public static IReadOnlyList<string>? Coordinate(StartupAction action, IReadOnlyList<string> paths, string? channelSuffix = null)
    {
        var name = $"ZIPMASTER-{action}-{Sanitize(Environment.UserName)}-S{GetSessionId()}{channelSuffix}";

        Mutex mutex;
        bool isLeader;
        try
        {
            mutex = new Mutex(initiallyOwned: true, @"Local\" + name, out isLeader);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "Batch coordination mutex");
            return paths;
        }

        try
        {
            if (!isLeader)
            {
                return SendToLeader(name, paths) ? null : paths;
            }

            return CollectFromFollowers(name, paths);
        }
        finally
        {
            if (isLeader)
            {
                try
                {
                    mutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                }
            }

            mutex.Dispose();
        }
    }

    private static bool SendToLeader(string name, IReadOnlyList<string> paths)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", name, PipeDirection.Out);
            client.Connect(2500);
            using var writer = new StreamWriter(client, new UTF8Encoding(false));
            foreach (var path in paths)
            {
                writer.WriteLine(path);
            }

            writer.Flush();
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Could not hand paths to the running ZIPMASTER instance ({ex.Message}); continuing alone.");
            return false;
        }
    }

    private static IReadOnlyList<string> CollectFromFollowers(string name, IReadOnlyList<string> initial)
    {
        var all = new List<string>(initial);
        while (true)
        {
            using var server = new NamedPipeServerStream(name, PipeDirection.In, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            using var cts = new CancellationTokenSource(QuietPeriod);
            try
            {
                server.WaitForConnectionAsync(cts.Token).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
                break; // nobody else is sending paths
            }
            catch (IOException)
            {
                break;
            }

            try
            {
                using var reader = new StreamReader(server, Encoding.UTF8);
                string? line;
                while ((line = reader.ReadLine()) is not null)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        all.Add(line.Trim());
                    }
                }
            }
            catch (IOException)
            {
                // A follower disconnected early; ignore it.
            }
        }

        return all.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string Sanitize(string value)
    {
        var builder = new StringBuilder();
        foreach (var c in value)
        {
            builder.Append(char.IsLetterOrDigit(c) ? c : '_');
        }

        return builder.ToString();
    }

    private static int GetSessionId()
    {
        try
        {
            return System.Diagnostics.Process.GetCurrentProcess().SessionId;
        }
        catch (Exception)
        {
            return 0;
        }
    }
}

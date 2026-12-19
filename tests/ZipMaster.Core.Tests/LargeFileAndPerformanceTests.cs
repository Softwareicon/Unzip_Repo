using System.Diagnostics;
using Xunit.Abstractions;
using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Tests;

/// <summary>Test plan items 8, 9 and 18.</summary>
public class LargeFileAndPerformanceTests
{
    private readonly ITestOutputHelper _output;

    public LargeFileAndPerformanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static string WriteLargeFile(string path, long size)
    {
        // Mix of compressible text and random blocks, written in chunks so the test itself uses little memory.
        var random = new Random(11);
        var block = new byte[1024 * 1024];
        var text = System.Text.Encoding.ASCII.GetBytes(TestData.Text(20_000));
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
        long written = 0;
        var i = 0;
        while (written < size)
        {
            var chunk = (int)Math.Min(block.Length, size - written);
            if (i++ % 2 == 0)
            {
                random.NextBytes(block);
                stream.Write(block, 0, chunk);
            }
            else
            {
                stream.Write(text, 0, Math.Min(chunk, text.Length));
                chunk = Math.Min(chunk, text.Length);
            }

            written += chunk;
        }

        return path;
    }

    [Fact]
    public void T08_T09_T18_Large_file_compress_and_extract_with_bounded_memory()
    {
        const long size = 160L * 1024 * 1024;
        using var dir = new TempDir();
        var file = WriteLargeFile(dir.Combine("large.bin"), size);
        var originalHash = TestData.Sha256(file);
        var zip = dir.Combine("large.zip");

        GC.Collect();
        var process = Process.GetCurrentProcess();
        process.Refresh();
        var memoryBefore = process.WorkingSet64;
        var reports = 0;
        var progress = new Progress<OperationProgress>(_ => Interlocked.Increment(ref reports));

        var stopwatch = Stopwatch.StartNew();
        var created = TestData.Service.CreateAsync(new CreateArchiveRequest
        {
            SourcePaths = new[] { file },
            DestinationPath = zip,
            Level = CompressionLevelOption.Fast,
        }, progress).GetAwaiter().GetResult();
        var compressTime = stopwatch.Elapsed;

        stopwatch.Restart();
        var output = dir.Combine("out");
        var extracted = TestData.Extract(zip, output);
        var extractTime = stopwatch.Elapsed;

        process.Refresh();
        var peakGrowth = process.PeakWorkingSet64 - memoryBefore;

        Assert.Equal(size, created.OriginalBytes);
        Assert.Equal(1, extracted.ProcessedFiles);
        Assert.Equal(originalHash, TestData.Sha256(Path.Combine(output, "large.bin")));
        Assert.True(reports > 0, "progress should be reported");

        _output.WriteLine($"File size:        {SizeFormatter.Format(size)}");
        _output.WriteLine($"Archive size:     {SizeFormatter.Format(created.CompressedBytes)} ({created.SavingsPercent:0.0}% saved)");
        _output.WriteLine($"Compress:         {compressTime.TotalSeconds:0.00} s ({size / 1048576.0 / compressTime.TotalSeconds:0} MB/s)");
        _output.WriteLine($"Extract:          {extractTime.TotalSeconds:0.00} s ({size / 1048576.0 / extractTime.TotalSeconds:0} MB/s)");
        _output.WriteLine($"Peak memory growth: {SizeFormatter.Format(peakGrowth)}");

        // Streaming: memory must not grow with the file size.
        Assert.True(peakGrowth < 120L * 1024 * 1024, $"Peak memory grew by {SizeFormatter.Format(peakGrowth)}");
    }

    [Fact]
    public void Many_small_files_are_handled_quickly()
    {
        using var dir = new TempDir();
        for (var i = 0; i < 2000; i++)
        {
            dir.WriteText($"Many/f{i % 20}/file{i}.txt", $"content {i}\n" + TestData.Text(2));
        }

        var stopwatch = Stopwatch.StartNew();
        var created = TestData.Create(new[] { dir.Combine("Many") }, dir.Combine("many.zip"));
        var extracted = TestData.Extract(dir.Combine("many.zip"), dir.Combine("out"));
        _output.WriteLine($"2,000 files compressed and extracted in {stopwatch.Elapsed.TotalSeconds:0.00} s");

        Assert.Equal(2000, created.ProcessedFiles);
        Assert.Equal(2000, extracted.ProcessedFiles);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(60));
    }
}

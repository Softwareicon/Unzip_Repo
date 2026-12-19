using ZipMaster.Core.Models;

namespace ZipMaster.Core.Tests;

/// <summary>Test plan item 13: cancelling never leaves half-written archives or files behind.</summary>
public class CancellationTests
{
    private static string BigFile(TempDir dir, string name, int megabytes)
    {
        var path = dir.Combine(name);
        using var stream = File.Create(path);
        var block = TestData.Random(1024 * 1024, 5);
        for (var i = 0; i < megabytes; i++)
        {
            stream.Write(block);
        }

        return path;
    }

    private static Progress<OperationProgress> CancelAt(CancellationTokenSource cts, double percent) =>
        new(p =>
        {
            if (p.Percent >= percent)
            {
                cts.Cancel();
            }
        });

    [Fact]
    public async Task T13_Cancel_compression_leaves_no_archive()
    {
        using var dir = new TempDir();
        var file = BigFile(dir, "big.bin", 64);
        var zip = dir.Combine("big.zip");
        using var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => TestData.Service.CreateAsync(new CreateArchiveRequest
        {
            SourcePaths = new[] { file },
            DestinationPath = zip,
            Level = CompressionLevelOption.Maximum,
        }, CancelAt(cts, 5), cts.Token));

        Assert.False(File.Exists(zip));
        Assert.Empty(Directory.EnumerateFiles(dir.Path, "*.zmtmp*"));
    }

    [Fact]
    public async Task T13_Cancel_extraction_leaves_no_partial_files()
    {
        using var dir = new TempDir();
        var file = BigFile(dir, "big.bin", 64);
        var zip = dir.Combine("big.zip");
        TestData.Create(new[] { file }, zip, level: CompressionLevelOption.Store);
        var output = dir.Combine("out");
        using var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => TestData.Service.ExtractAsync(new ExtractRequest
        {
            ArchivePath = zip,
            DestinationDirectory = output,
        }, CancelAt(cts, 5), cts.Token));

        Assert.False(File.Exists(Path.Combine(output, "big.bin")));
        Assert.Empty(Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task T13_Cancel_adding_files_leaves_original_archive_unchanged()
    {
        using var dir = new TempDir();
        var small = dir.WriteText("small.txt", "small");
        var zip = dir.Combine("a.zip");
        TestData.Create(new[] { small }, zip);
        var before = TestData.Sha256(zip);
        var big = BigFile(dir, "big.bin", 64);
        using var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => TestData.Service.AddAsync(new AddToArchiveRequest
        {
            ArchivePath = zip,
            SourcePaths = new[] { big },
            Level = CompressionLevelOption.Maximum,
        }, CancelAt(cts, 10), cts.Token));

        Assert.Equal(before, TestData.Sha256(zip));
        Assert.Empty(Directory.EnumerateFiles(dir.Path, "*.zmtmp*"));
    }

    [Fact]
    public async Task Already_cancelled_token_does_nothing()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("a.txt", "a");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => TestData.Service.CreateAsync(new CreateArchiveRequest
        {
            SourcePaths = new[] { file },
            DestinationPath = dir.Combine("a.zip"),
        }, null, cts.Token));
        Assert.False(File.Exists(dir.Combine("a.zip")));
    }
}

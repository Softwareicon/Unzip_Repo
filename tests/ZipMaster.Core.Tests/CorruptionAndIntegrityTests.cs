using ZipMaster.Core.Models;

namespace ZipMaster.Core.Tests;

/// <summary>Test plan items 10 and 14.</summary>
public class CorruptionAndIntegrityTests
{
    private static string MakeZip(TempDir dir, CompressionLevelOption level = CompressionLevelOption.Normal)
    {
        dir.WriteText("C/a.txt", TestData.Text(3000));
        dir.WriteText("C/b.txt", TestData.Text(1000));
        var zip = dir.Combine("c.zip");
        TestData.Create(new[] { dir.Combine("C") }, zip, level: level);
        return zip;
    }

    [Fact]
    public void T14_Healthy_archive_passes_integrity_test()
    {
        using var dir = new TempDir();
        var zip = MakeZip(dir);
        var report = TestData.Service.TestAsync(zip).GetAwaiter().GetResult();
        Assert.True(report.IsHealthy);
        Assert.Equal(2, report.TestedEntries);
        Assert.Equal(2, report.PassedEntries);
    }

    [Fact]
    public void T10_Truncated_archive_is_reported_as_damaged()
    {
        using var dir = new TempDir();
        var zip = MakeZip(dir);
        var bytes = File.ReadAllBytes(zip);
        File.WriteAllBytes(zip, bytes[..(bytes.Length / 2)]);

        var ex = Record.Exception(() => TestData.Service.List(zip));
        Assert.True(ex is CorruptArchiveException or UnsupportedArchiveException, ex?.GetType().Name);
        Assert.ThrowsAny<ZipMasterException>(() => TestData.Extract(zip, dir.Combine("out")));
    }

    [Fact]
    public void T10_Not_an_archive_is_reported_clearly()
    {
        using var dir = new TempDir();
        var fake = dir.WriteBytes("fake.zip", TestData.Random(4096));
        Assert.ThrowsAny<ZipMasterException>(() => TestData.Service.List(fake));
        var text = dir.WriteText("notes.rar", "this is just text");
        Assert.ThrowsAny<ZipMasterException>(() => TestData.Service.List(text));
    }

    [Theory]
    [InlineData(CompressionLevelOption.Normal)]
    [InlineData(CompressionLevelOption.Store)]
    public void T10_T14_Damaged_data_is_detected_by_test_and_extract(CompressionLevelOption level)
    {
        using var dir = new TempDir();
        var zip = MakeZip(dir, level);
        var bytes = File.ReadAllBytes(zip);
        // Flip bytes inside the data of the first entry (after its local header).
        for (var i = 120; i < 140; i++)
        {
            bytes[i] ^= 0x5A;
        }

        File.WriteAllBytes(zip, bytes);

        var report = TestData.Service.TestAsync(zip).GetAwaiter().GetResult();
        Assert.False(report.IsHealthy);
        Assert.NotEmpty(report.Problems);

        var output = dir.Combine("out");
        OperationSummary? summary = null;
        var ex = Record.Exception(() => summary = TestData.Extract(zip, output));
        if (ex is null)
        {
            Assert.True(summary!.FailedFiles >= 1);
            Assert.NotEqual(OperationStatus.Success, summary.Status);
        }
        else
        {
            Assert.IsAssignableFrom<ZipMasterException>(ex);
        }

        // A damaged file must never be left behind half-written.
        Assert.Empty(Directory.Exists(output) ? Directory.EnumerateFiles(output, "*.zmpart", SearchOption.AllDirectories) : Array.Empty<string>());
    }

    [Fact]
    public void Damaged_tar_gz_is_reported()
    {
        using var dir = new TempDir();
        var bytes = File.ReadAllBytes(Fixtures.Path("sample.tar.gz"));
        var damaged = dir.WriteBytes("damaged.tar.gz", bytes[..(bytes.Length * 2 / 3)]);
        var report = TestData.Service.TestAsync(damaged).GetAwaiter().GetResult();
        Assert.False(report.IsHealthy);
    }

    [Fact]
    public void Missing_archive_is_reported()
    {
        Assert.Throws<ZipMasterException>(() => TestData.Service.List("/definitely/not/here.zip"));
    }
}

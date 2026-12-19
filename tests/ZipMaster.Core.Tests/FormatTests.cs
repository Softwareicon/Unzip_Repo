using ZipMaster.Core.Models;

namespace ZipMaster.Core.Tests;

/// <summary>Reading archives made by 7-Zip, WinRAR, GNU tar, gzip, bzip2, xz and Info-ZIP.</summary>
public class FormatTests
{
    [Theory]
    [InlineData("sample-infozip.zip", ArchiveFormat.Zip)]
    [InlineData("sample.7z", ArchiveFormat.SevenZip)]
    [InlineData("sample.rar", ArchiveFormat.Rar)]
    [InlineData("sample.tar", ArchiveFormat.Tar)]
    [InlineData("sample.tar.gz", ArchiveFormat.TarGz)]
    [InlineData("sample.tar.bz2", ArchiveFormat.TarBz2)]
    [InlineData("sample.tar.xz", ArchiveFormat.TarXz)]
    public void Lists_and_extracts_archive_formats(string fixture, ArchiveFormat format)
    {
        var path = Fixtures.Path(fixture);
        var contents = TestData.Service.List(path);
        Assert.Equal(format, contents.Format);
        Assert.Equal(4, contents.FileCount);
        Assert.Contains(contents.Entries, e => e.Path == "fixture-src/docs/notes ü 文件 नमस्ते.txt");

        using var dir = new TempDir();
        var summary = TestData.Extract(path, dir.Path);
        Assert.Equal(4, summary.ProcessedFiles);
        Fixtures.AssertMatchesManifest(dir.Path);
        Assert.True(Directory.Exists(Path.Combine(dir.Path, "fixture-src", "empty")));

        var report = TestData.Service.TestAsync(path).GetAwaiter().GetResult();
        Assert.True(report.IsHealthy, string.Join("; ", report.Problems));
        Assert.Equal(4, report.TestedEntries);
    }

    [Theory]
    [InlineData("single.txt.gz", ArchiveFormat.GZip)]
    [InlineData("single.txt.bz2", ArchiveFormat.BZip2)]
    [InlineData("single.txt.xz", ArchiveFormat.Xz)]
    public void Extracts_single_compressed_files(string fixture, ArchiveFormat format)
    {
        var path = Fixtures.Path(fixture);
        var contents = TestData.Service.List(path);
        Assert.Equal(format, contents.Format);
        Assert.Equal("single.txt", Assert.Single(contents.Entries).Path);

        using var dir = new TempDir();
        TestData.Extract(path, dir.Path);
        Assert.Equal(string.Concat(Enumerable.Repeat("single compressed file\n", 300)), File.ReadAllText(Path.Combine(dir.Path, "single.txt")));
    }

    [Theory]
    [InlineData("sample.7z")]
    [InlineData("sample.rar")]
    [InlineData("sample.tar.gz")]
    public void Extract_selected_entries_from_other_formats(string fixture)
    {
        using var dir = new TempDir();
        var summary = TestData.Extract(Fixtures.Path(fixture), dir.Path, selected: new[] { "fixture-src/docs" });
        Assert.Equal(2, summary.ProcessedFiles);
        Assert.False(File.Exists(Path.Combine(dir.Path, "fixture-src", "readme.txt")));
    }

    [Theory]
    [InlineData("sample.7z")]
    [InlineData("sample.rar")]
    [InlineData("sample.tar")]
    public void Non_zip_archives_are_read_only(string fixture)
    {
        using var dir = new TempDir();
        var copy = Path.Combine(dir.Path, fixture);
        File.Copy(Fixtures.Path(fixture), copy);
        var file = dir.WriteText("new.txt", "x");

        Assert.False(TestData.Service.List(copy).CanModify);
        Assert.Throws<ArchiveReadOnlyException>(() =>
            TestData.Service.DeleteAsync(copy, new[] { "fixture-src/readme.txt" }).GetAwaiter().GetResult());
        Assert.Throws<ArchiveReadOnlyException>(() => TestData.Service.AddAsync(new AddToArchiveRequest
        {
            ArchivePath = copy,
            SourcePaths = new[] { file },
        }).GetAwaiter().GetResult());
    }

    [Fact]
    public void Format_is_detected_from_content_when_extension_is_wrong()
    {
        using var dir = new TempDir();
        var renamed = Path.Combine(dir.Path, "actually-7z.zip");
        File.Copy(Fixtures.Path("sample.7z"), renamed);
        Assert.Equal(ArchiveFormat.SevenZip, ArchiveFormatInfo.Detect(renamed));
        Assert.Equal(4, TestData.Service.List(renamed).FileCount);
    }

    [Fact]
    public void Encrypted_7z_with_encrypted_headers_requires_password_to_list()
    {
        Assert.ThrowsAny<ZipMasterException>(() => TestData.Service.List(Fixtures.Path("sample-encrypted.7z")));
        var contents = TestData.Service.List(Fixtures.Path("sample-encrypted.7z"), Fixtures.Password);
        Assert.Equal(4, contents.FileCount);
    }
}

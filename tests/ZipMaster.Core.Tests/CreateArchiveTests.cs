using System.IO.Compression;
using ZipMaster.Core.Models;

namespace ZipMaster.Core.Tests;

/// <summary>Test plan items 1, 2, 3 and 17 (originals unchanged).</summary>
public class CreateArchiveTests
{
    [Fact]
    public void T01_Create_zip_from_a_single_file()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("report.txt", TestData.Text());
        var zip = dir.Combine("report.zip");

        var summary = TestData.Create(new[] { file }, zip);

        Assert.True(summary.Succeeded);
        Assert.Equal(1, summary.ProcessedFiles);
        Assert.True(File.Exists(zip));
        Assert.True(summary.CompressedBytes < summary.OriginalBytes, "text should compress");
        Assert.True(summary.SavingsPercent > 50);
        Assert.True(summary.CompressionRatio > 2);

        var contents = TestData.Service.List(zip);
        var entry = Assert.Single(contents.Entries);
        Assert.Equal("report.txt", entry.Path);
        Assert.Equal(new FileInfo(file).Length, entry.Size);
    }

    [Fact]
    public void T02_Create_zip_from_multiple_files_of_different_types()
    {
        using var dir = new TempDir();
        var files = new[]
        {
            dir.WriteText("in/notes.txt", TestData.Text()),
            dir.WriteText("in/table.csv", "a,b,c\n" + string.Concat(Enumerable.Repeat("1,2,3\n", 2000))),
            dir.WriteBytes("in/photo.jpg", TestData.Random(30_000, 1)),
            dir.WriteBytes("in/movie.mp4", TestData.Random(50_000, 2)),
            dir.WriteBytes("in/program.exe", TestData.Random(10_000, 3)),
            dir.WriteBytes("in/empty.pdf", Array.Empty<byte>()),
        };
        var zip = dir.Combine("multi.zip");

        var summary = TestData.Create(files, zip);

        Assert.Equal(files.Length, summary.ProcessedFiles);
        var names = TestData.Service.List(zip).Entries.Select(e => e.Path).OrderBy(n => n).ToArray();
        Assert.Equal(files.Select(Path.GetFileName).OrderBy(n => n).ToArray(), names);
        Assert.Equal(files.Length, summary.EntryResults.Count);
        Assert.Contains(summary.EntryResults, r => r.Name == "photo.jpg" && r.AlreadyCompressed);
        Assert.Contains(summary.EntryResults, r => r.Name == "notes.txt" && !r.AlreadyCompressed && r.SavedPercent > 50);
    }

    [Fact]
    public void T03_Create_zip_from_folders_preserves_structure_and_empty_folders()
    {
        using var dir = new TempDir();
        dir.WriteText("Project/readme.md", "# Readme");
        dir.WriteText("Project/src/app.cs", TestData.Text(20));
        dir.WriteText("Project/src/lib/util.cs", TestData.Text(10));
        Directory.CreateDirectory(dir.Combine("Project", "empty"));
        var zip = dir.Combine("project.zip");

        var summary = TestData.Create(new[] { dir.Combine("Project") }, zip);

        Assert.Equal(3, summary.ProcessedFiles);
        var entries = TestData.Service.List(zip).Entries;
        Assert.Contains(entries, e => e.Path == "Project/readme.md");
        Assert.Contains(entries, e => e.Path == "Project/src/app.cs");
        Assert.Contains(entries, e => e.Path == "Project/src/lib/util.cs");
        Assert.Contains(entries, e => e.Path == "Project/empty" && e.IsDirectory);

        var output = dir.Combine("out");
        TestData.Extract(zip, output);
        Assert.True(Directory.Exists(Path.Combine(output, "Project", "empty")));
        Assert.Equal(TestData.HashTree(dir.Combine("Project")), TestData.HashTree(Path.Combine(output, "Project")));
    }

    [Fact]
    public void Flatten_option_stores_all_files_at_root_with_unique_names()
    {
        using var dir = new TempDir();
        dir.WriteText("A/x/readme.txt", "1");
        dir.WriteText("A/y/readme.txt", "2");
        var zip = dir.Combine("flat.zip");

        TestData.Create(new[] { dir.Combine("A") }, zip, preserve: false);

        var names = TestData.Service.List(zip).Entries.Select(e => e.Path).OrderBy(n => n).ToArray();
        Assert.Equal(new[] { "readme (2).txt", "readme.txt" }, names);
    }

    [Theory]
    [InlineData(CompressionLevelOption.Store)]
    [InlineData(CompressionLevelOption.Fastest)]
    [InlineData(CompressionLevelOption.Fast)]
    [InlineData(CompressionLevelOption.Normal)]
    [InlineData(CompressionLevelOption.Maximum)]
    public void Every_compression_level_produces_a_valid_archive(CompressionLevelOption level)
    {
        using var dir = new TempDir();
        var file = dir.WriteText("data.txt", TestData.Text(2000));
        var zip = dir.Combine($"{level}.zip");

        var summary = TestData.Create(new[] { file }, zip, level: level);

        if (level == CompressionLevelOption.Store)
        {
            Assert.True(summary.CompressedBytes >= summary.OriginalBytes);
            Assert.True(TestData.Service.List(zip).Entries.Single().IsStored);
        }
        else
        {
            Assert.True(summary.CompressedBytes < summary.OriginalBytes / 5);
        }

        var report = TestData.Service.TestAsync(zip).GetAwaiter().GetResult();
        Assert.True(report.IsHealthy, string.Join("; ", report.Problems));
    }

    [Fact]
    public void Maximum_is_not_larger_than_fastest()
    {
        using var dir = new TempDir();
        var text = string.Join('\n', Enumerable.Range(0, 40_000).Select(i => $"row {i % 977},{i * 31 % 1013},value{i % 89}"));
        var file = dir.WriteText("data.csv", text);
        var fast = TestData.Create(new[] { file }, dir.Combine("fast.zip"), level: CompressionLevelOption.Fastest);
        var max = TestData.Create(new[] { file }, dir.Combine("max.zip"), level: CompressionLevelOption.Maximum);
        Assert.True(max.CompressedBytes <= fast.CompressedBytes);
    }

    [Fact]
    public void T17_Original_files_are_never_modified()
    {
        using var dir = new TempDir();
        dir.WriteText("src/a.txt", TestData.Text());
        dir.WriteBytes("src/b.bin", TestData.Random(100_000));
        var before = TestData.HashTree(dir.Combine("src"));
        var times = Directory.EnumerateFiles(dir.Combine("src")).ToDictionary(f => f, File.GetLastWriteTimeUtc);

        TestData.Create(new[] { dir.Combine("src") }, dir.Combine("out.zip"), password: "pw");

        Assert.Equal(before, TestData.HashTree(dir.Combine("src")));
        foreach (var (file, time) in times)
        {
            Assert.Equal(time, File.GetLastWriteTimeUtc(file));
        }
    }

    [Fact]
    public void Existing_archive_is_not_replaced_unless_requested()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("a.txt", "hello");
        var zip = dir.Combine("a.zip");
        TestData.Create(new[] { file }, zip);
        var hash = TestData.Sha256(zip);

        Assert.Throws<ZipMasterException>(() => TestData.Create(new[] { file }, zip));
        Assert.Equal(hash, TestData.Sha256(zip));

        var summary = TestData.Service.CreateAsync(new CreateArchiveRequest
        {
            SourcePaths = new[] { file }, DestinationPath = zip, OverwriteExisting = true,
        }).GetAwaiter().GetResult();
        Assert.True(summary.Succeeded);
    }

    [Fact]
    public void Archive_saved_inside_the_source_folder_does_not_include_itself()
    {
        using var dir = new TempDir();
        dir.WriteText("Folder/a.txt", "a");
        var zip = dir.Combine("Folder", "Folder.zip");

        TestData.Create(new[] { dir.Combine("Folder") }, zip);

        Assert.DoesNotContain(TestData.Service.List(zip).Entries, e => e.Name.EndsWith(".zip"));
        Assert.Empty(Directory.EnumerateFiles(dir.Path, "*.zmtmp*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Tar_and_tar_gz_archives_round_trip()
    {
        using var dir = new TempDir();
        dir.WriteText("T/a.txt", TestData.Text());
        dir.WriteBytes("T/sub/b.bin", TestData.Random(5000));
        foreach (var (format, name) in new[] { (ArchiveFormat.Tar, "t.tar"), (ArchiveFormat.TarGz, "t.tar.gz") })
        {
            var archive = dir.Combine(name);
            var summary = TestData.Create(new[] { dir.Combine("T") }, archive, format: format);
            Assert.Equal(2, summary.ProcessedFiles);
            Assert.Equal(format, TestData.Service.List(archive).Format);

            var output = dir.Combine("out-" + format);
            TestData.Extract(archive, output);
            Assert.Equal(TestData.HashTree(dir.Combine("T")), TestData.HashTree(Path.Combine(output, "T")));
        }
    }

    [Fact]
    public void Password_is_rejected_for_tar()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("a.txt", "a");
        Assert.Throws<UnsupportedArchiveException>(() =>
            TestData.Create(new[] { file }, dir.Combine("a.tar"), password: "x", format: ArchiveFormat.Tar));
    }

    [Fact]
    public void Zip_created_by_ZIPMASTER_opens_with_System_IO_Compression()
    {
        using var dir = new TempDir();
        dir.WriteText("I/hello.txt", TestData.Text());
        dir.WriteBytes("I/data.bin", TestData.Random(20_000));
        var zip = dir.Combine("interop.zip");
        TestData.Create(new[] { dir.Combine("I") }, zip);

        var output = dir.Combine("bcl");
        ZipFile.ExtractToDirectory(zip, output);
        Assert.Equal(TestData.HashTree(dir.Combine("I")), TestData.HashTree(Path.Combine(output, "I")));
    }

    [Fact]
    public void Zip_created_by_System_IO_Compression_opens_in_ZIPMASTER()
    {
        using var dir = new TempDir();
        dir.WriteText("S/hello.txt", TestData.Text());
        var zip = dir.Combine("bcl.zip");
        ZipFile.CreateFromDirectory(dir.Combine("S"), zip, CompressionLevel.Optimal, includeBaseDirectory: true);

        var output = dir.Combine("out");
        var summary = TestData.Extract(zip, output);
        Assert.Equal(1, summary.ProcessedFiles);
        Assert.Equal(TestData.HashTree(dir.Combine("S")), TestData.HashTree(Path.Combine(output, "S")));
    }

    [Fact]
    public void Missing_sources_are_reported()
    {
        using var dir = new TempDir();
        Assert.Throws<ZipMasterException>(() => TestData.Create(new[] { dir.Combine("nope.txt") }, dir.Combine("x.zip")));
    }
}

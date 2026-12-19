using ZipMaster.Core.Models;

namespace ZipMaster.Core.Tests;

/// <summary>Test plan items 4, 5, 11 and 17 (SHA-256 verification).</summary>
public class ExtractTests
{
    private static (TempDir Dir, string Zip) MakeArchive()
    {
        var dir = new TempDir();
        dir.WriteText("Data/one.txt", TestData.Text());
        dir.WriteText("Data/docs/two.txt", "two");
        dir.WriteBytes("Data/docs/deep/three.bin", TestData.Random(64_000));
        dir.WriteText("Data/other/four.txt", "four");
        var zip = dir.Combine("data.zip");
        TestData.Create(new[] { dir.Combine("Data") }, zip);
        return (dir, zip);
    }

    [Fact]
    public void T04_Extract_complete_archive_and_verify_SHA256()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        var output = dir.Combine("out");

        var summary = TestData.Extract(zip, output);

        Assert.Equal(4, summary.ProcessedFiles);
        Assert.Equal(OperationStatus.Success, summary.Status);
        Assert.Equal(TestData.HashTree(dir.Combine("Data")), TestData.HashTree(Path.Combine(output, "Data")));
        Assert.Empty(Directory.EnumerateFiles(output, "*.zmpart", SearchOption.AllDirectories));
    }

    [Fact]
    public void T05_Extract_selected_files_and_folders()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        var output = dir.Combine("sel");

        var summary = TestData.Extract(zip, output, selected: new[] { "Data/one.txt", "Data/docs" });

        Assert.Equal(3, summary.ProcessedFiles);
        Assert.True(File.Exists(Path.Combine(output, "Data", "one.txt")));
        Assert.True(File.Exists(Path.Combine(output, "Data", "docs", "deep", "three.bin")));
        Assert.False(File.Exists(Path.Combine(output, "Data", "other", "four.txt")));
    }

    [Fact]
    public void Extract_selected_relative_to_current_folder()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        var output = dir.Combine("rel");

        TestData.Extract(zip, output, selected: new[] { "Data/docs/deep", "Data/docs/two.txt" }, relativeRoot: "Data/docs");

        Assert.True(File.Exists(Path.Combine(output, "two.txt")));
        Assert.True(File.Exists(Path.Combine(output, "deep", "three.bin")));
    }

    [Fact]
    public void Extract_without_folder_structure_flattens()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        var output = dir.Combine("flat");

        TestData.Extract(zip, output, preserve: false);

        Assert.Equal(4, Directory.GetFiles(output).Length);
        Assert.Empty(Directory.GetDirectories(output));
    }

    [Fact]
    public void Selecting_missing_items_reports_an_error()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        Assert.Throws<ZipMasterException>(() => TestData.Extract(zip, dir.Combine("x"), selected: new[] { "nope.txt" }));
    }

    [Fact]
    public void T11_Duplicate_names_overwrite_mode_replaces()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        var output = dir.Combine("dup");
        var target = Path.Combine(output, "Data", "docs", "two.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "OLD");
        File.SetAttributes(target, FileAttributes.ReadOnly);

        TestData.Extract(zip, output, mode: OverwriteMode.Overwrite);

        Assert.Equal("two", File.ReadAllText(target));
    }

    [Fact]
    public void T11_Duplicate_names_skip_mode_keeps_existing()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        var output = dir.Combine("dup");
        var target = Path.Combine(output, "Data", "docs", "two.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "OLD");

        var summary = TestData.Extract(zip, output, mode: OverwriteMode.Skip);

        Assert.Equal("OLD", File.ReadAllText(target));
        Assert.Equal(1, summary.SkippedFiles);
        Assert.Equal(3, summary.ProcessedFiles);
    }

    [Fact]
    public void T11_Duplicate_names_keep_both_renames_new_file()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        var output = dir.Combine("dup");
        var target = Path.Combine(output, "Data", "docs", "two.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "OLD");

        TestData.Extract(zip, output, mode: OverwriteMode.KeepBoth);

        Assert.Equal("OLD", File.ReadAllText(target));
        Assert.Equal("two", File.ReadAllText(Path.Combine(output, "Data", "docs", "two (2).txt")));
    }

    [Fact]
    public void T11_Ask_mode_uses_resolver_and_apply_to_all()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        var output = dir.Combine("ask");
        TestData.Extract(zip, output);
        var calls = 0;

        var summary = TestData.Extract(zip, output, mode: OverwriteMode.Ask, resolver: conflict =>
        {
            calls++;
            Assert.True(File.Exists(conflict.ExistingPath));
            return new ConflictResolution(ConflictDecision.Skip, ApplyToAll: true);
        });

        Assert.Equal(1, calls);
        Assert.Equal(4, summary.SkippedFiles);
    }

    [Fact]
    public void T11_Ask_mode_cancel_stops_extraction()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        var output = dir.Combine("cancel");
        TestData.Extract(zip, output);

        Assert.ThrowsAny<OperationCanceledException>(() => TestData.Extract(zip, output, mode: OverwriteMode.Ask,
            resolver: _ => new ConflictResolution(ConflictDecision.Cancel, false)));
    }

    [Fact]
    public void Ask_mode_without_resolver_never_overwrites()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        var output = dir.Combine("noresolver");
        var target = Path.Combine(output, "Data", "one.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "OLD");

        TestData.Extract(zip, output, mode: OverwriteMode.Ask);

        Assert.Equal("OLD", File.ReadAllText(target));
        Assert.True(File.Exists(Path.Combine(output, "Data", "one (2).txt")));
    }

    [Fact]
    public void Conflict_count_is_reported_before_extraction()
    {
        var (dir, zip) = MakeArchive();
        using var _ = dir;
        var output = dir.Combine("count");
        TestData.Extract(zip, output);
        var contents = TestData.Service.List(zip);
        var count = Services.ArchiveService.CountExtractionConflicts(contents, new ExtractRequest
        {
            ArchivePath = zip,
            DestinationDirectory = output,
        });
        Assert.Equal(4, count);
    }

    [Fact]
    public void Timestamps_are_restored()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("t.txt", "time");
        var when = new DateTime(2021, 5, 17, 10, 30, 0, DateTimeKind.Local);
        File.SetLastWriteTime(file, when);
        var zip = dir.Combine("t.zip");
        TestData.Create(new[] { file }, zip);

        TestData.Extract(zip, dir.Combine("out"));

        var restored = File.GetLastWriteTime(Path.Combine(dir.Combine("out"), "t.txt"));
        Assert.True(Math.Abs((restored - when).TotalSeconds) <= 2);
    }
}

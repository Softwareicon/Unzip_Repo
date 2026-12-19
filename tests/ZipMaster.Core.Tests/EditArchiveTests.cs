using ZipMaster.Core.Models;

namespace ZipMaster.Core.Tests;

/// <summary>Adding, updating, deleting and renaming entries in existing ZIP archives.</summary>
public class EditArchiveTests
{
    private static string[] Names(string zip, string? password = null) =>
        TestData.Service.List(zip, password).Entries.Where(e => !e.IsDirectory).Select(e => e.Path).OrderBy(n => n, StringComparer.Ordinal).ToArray();

    private static string ReadEntry(TempDir dir, string zip, string entry, string? password = null)
    {
        var output = dir.Combine("read-" + Guid.NewGuid().ToString("N")[..6]);
        TestData.Extract(zip, output, password, selected: new[] { entry });
        return File.ReadAllText(Path.Combine(new[] { output }.Concat(entry.Split('/')).ToArray()));
    }

    [Fact]
    public void Add_files_to_existing_archive()
    {
        using var dir = new TempDir();
        var a = dir.WriteText("a.txt", "A");
        var zip = dir.Combine("x.zip");
        TestData.Create(new[] { a }, zip);
        var b = dir.WriteText("more/b.txt", "B");
        var folder = dir.Combine("more");

        var summary = TestData.Service.AddAsync(new AddToArchiveRequest { ArchivePath = zip, SourcePaths = new[] { folder } })
            .GetAwaiter().GetResult();

        Assert.Equal(1, summary.ProcessedFiles);
        Assert.Equal(new[] { "a.txt", "more/b.txt" }, Names(zip));
        Assert.True(TestData.Service.TestAsync(zip).GetAwaiter().GetResult().IsHealthy);
        _ = b;
    }

    [Fact]
    public void Add_into_a_folder_inside_the_archive()
    {
        using var dir = new TempDir();
        var a = dir.WriteText("a.txt", "A");
        var zip = dir.Combine("x.zip");
        TestData.Create(new[] { a }, zip);
        var c = dir.WriteText("c.txt", "C");

        TestData.Service.AddAsync(new AddToArchiveRequest { ArchivePath = zip, SourcePaths = new[] { c }, TargetFolder = "docs/2024" })
            .GetAwaiter().GetResult();

        Assert.Equal(new[] { "a.txt", "docs/2024/c.txt" }, Names(zip));
    }

    [Fact]
    public void Adding_a_file_with_the_same_name_replaces_it()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("a.txt", "version 1");
        var zip = dir.Combine("x.zip");
        TestData.Create(new[] { file }, zip);
        File.WriteAllText(file, "version 2");

        TestData.Service.AddAsync(new AddToArchiveRequest { ArchivePath = zip, SourcePaths = new[] { file } }).GetAwaiter().GetResult();

        Assert.Equal(new[] { "a.txt" }, Names(zip));
        Assert.Equal("version 2", ReadEntry(dir, zip, "a.txt"));
    }

    [Fact]
    public void Update_mode_only_replaces_newer_files()
    {
        using var dir = new TempDir();
        var old = dir.WriteText("old.txt", "old v1");
        var changed = dir.WriteText("changed.txt", "changed v1");
        File.SetLastWriteTime(old, new DateTime(2020, 1, 1));
        File.SetLastWriteTime(changed, new DateTime(2020, 1, 1));
        var zip = dir.Combine("x.zip");
        TestData.Create(new[] { old, changed }, zip);

        File.WriteAllText(changed, "changed v2");
        File.SetLastWriteTime(changed, new DateTime(2024, 6, 1));
        var added = dir.WriteText("new.txt", "brand new");

        var summary = TestData.Service.AddAsync(new AddToArchiveRequest
        {
            ArchivePath = zip,
            SourcePaths = new[] { old, changed, added },
            Mode = AddMode.UpdateNewerOnly,
        }).GetAwaiter().GetResult();

        Assert.Equal(2, summary.ProcessedFiles);
        Assert.Equal(1, summary.SkippedFiles);
        Assert.Equal("changed v2", ReadEntry(dir, zip, "changed.txt"));
        Assert.Equal(new[] { "changed.txt", "new.txt", "old.txt" }, Names(zip));
    }

    [Fact]
    public void Update_with_nothing_newer_leaves_archive_unchanged()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("a.txt", "a");
        File.SetLastWriteTime(file, new DateTime(2020, 1, 1));
        var zip = dir.Combine("x.zip");
        TestData.Create(new[] { file }, zip);
        var hash = TestData.Sha256(zip);

        var summary = TestData.Service.AddAsync(new AddToArchiveRequest { ArchivePath = zip, SourcePaths = new[] { file }, Mode = AddMode.UpdateNewerOnly })
            .GetAwaiter().GetResult();

        Assert.Equal("Archive is already up to date", summary.Title);
        Assert.Equal(hash, TestData.Sha256(zip));
    }

    [Fact]
    public void Adding_to_a_missing_archive_creates_it()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("a.txt", "a");
        var zip = dir.Combine("new.zip");
        TestData.Service.AddAsync(new AddToArchiveRequest { ArchivePath = zip, SourcePaths = new[] { file } }).GetAwaiter().GetResult();
        Assert.Equal(new[] { "a.txt" }, Names(zip));
    }

    [Fact]
    public void Delete_files_and_folders()
    {
        using var dir = new TempDir();
        dir.WriteText("D/keep.txt", "keep");
        dir.WriteText("D/remove.txt", "remove");
        dir.WriteText("D/folder/x.txt", "x");
        dir.WriteText("D/folder/y.txt", "y");
        var zip = dir.Combine("d.zip");
        TestData.Create(new[] { dir.Combine("D") }, zip);

        var summary = TestData.Service.DeleteAsync(zip, new[] { "D/remove.txt", "D/folder" }).GetAwaiter().GetResult();

        Assert.Equal(3, summary.ProcessedFiles);
        Assert.Equal(new[] { "D/keep.txt" }, Names(zip));
        Assert.DoesNotContain(TestData.Service.List(zip).Entries, e => e.Path.StartsWith("D/folder"));
        Assert.True(TestData.Service.TestAsync(zip).GetAwaiter().GetResult().IsHealthy);
    }

    [Fact]
    public void Rename_file_and_folder()
    {
        using var dir = new TempDir();
        dir.WriteText("R/old.txt", "content");
        dir.WriteText("R/sub/inner.txt", "inner");
        var zip = dir.Combine("r.zip");
        TestData.Create(new[] { dir.Combine("R") }, zip);

        TestData.Service.RenameAsync(zip, "R/old.txt", "new name.txt").GetAwaiter().GetResult();
        TestData.Service.RenameAsync(zip, "R/sub", "renamed").GetAwaiter().GetResult();

        Assert.Equal(new[] { "R/new name.txt", "R/renamed/inner.txt" }, Names(zip));
        Assert.Equal("content", ReadEntry(dir, zip, "R/new name.txt"));
        Assert.True(TestData.Service.TestAsync(zip).GetAwaiter().GetResult().IsHealthy);
    }

    [Fact]
    public void Rename_rejects_conflicts_and_invalid_names()
    {
        using var dir = new TempDir();
        dir.WriteText("R/a.txt", "a");
        dir.WriteText("R/b.txt", "b");
        var zip = dir.Combine("r.zip");
        TestData.Create(new[] { dir.Combine("R") }, zip);

        Assert.Throws<ZipMasterException>(() => TestData.Service.RenameAsync(zip, "R/a.txt", "b.txt").GetAwaiter().GetResult());
        Assert.Throws<ZipMasterException>(() => TestData.Service.RenameAsync(zip, "R/a.txt", "bad/name").GetAwaiter().GetResult());
        Assert.Throws<ZipMasterException>(() => TestData.Service.RenameAsync(zip, "R/missing.txt", "c.txt").GetAwaiter().GetResult());
    }

    [Fact]
    public void Editing_an_encrypted_archive_keeps_it_encrypted()
    {
        using var dir = new TempDir();
        dir.WriteText("E/a.txt", TestData.Text());
        dir.WriteText("E/b.txt", "bbb");
        var zip = dir.Combine("e.zip");
        const string password = "s3cret!";
        TestData.Create(new[] { dir.Combine("E") }, zip, password);
        var extra = dir.WriteText("extra.txt", "extra");

        Assert.Throws<PasswordRequiredException>(() => TestData.Service.RenameAsync(zip, "E/a.txt", "z.txt").GetAwaiter().GetResult());

        TestData.Service.RenameAsync(zip, "E/a.txt", "renamed.txt", password).GetAwaiter().GetResult();
        TestData.Service.AddAsync(new AddToArchiveRequest
        {
            ArchivePath = zip, SourcePaths = new[] { extra }, Password = password, EncryptNewEntries = true,
        }).GetAwaiter().GetResult();
        TestData.Service.DeleteAsync(zip, new[] { "E/b.txt" }, password).GetAwaiter().GetResult();

        var contents = TestData.Service.List(zip, password);
        Assert.All(contents.Entries.Where(e => !e.IsDirectory), e => Assert.True(e.IsEncrypted, e.Path));
        Assert.Equal(new[] { "E/renamed.txt", "extra.txt" }, Names(zip, password));
        Assert.Throws<PasswordRequiredException>(() => TestData.Extract(zip, dir.Combine("nopw")));
        Assert.Equal(TestData.Text(), ReadEntry(dir, zip, "E/renamed.txt", password));
        Assert.True(TestData.Service.TestAsync(zip, password).GetAwaiter().GetResult().IsHealthy);
    }

    [Fact]
    public void Wrong_password_during_edit_leaves_archive_unchanged()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("a.txt", TestData.Text());
        var zip = dir.Combine("e.zip");
        TestData.Create(new[] { file }, zip, "right");
        var hash = TestData.Sha256(zip);

        Assert.Throws<WrongPasswordException>(() => TestData.Service.RenameAsync(zip, "a.txt", "b.txt", "wrong").GetAwaiter().GetResult());
        Assert.Equal(hash, TestData.Sha256(zip));
    }
}

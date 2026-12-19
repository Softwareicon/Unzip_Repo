using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Tests;

/// <summary>Zip Slip / path traversal protection (security requirements) and test plan item 12.</summary>
public class SecurityAndNamesTests
{
    [Fact]
    public void Zip_slip_entries_are_blocked_and_nothing_escapes_the_destination()
    {
        using var dir = new TempDir();
        var destination = dir.Combine("deep", "dest");

        var summary = TestData.Extract(Fixtures.Path("zip-slip.zip"), destination);

        Assert.True(File.Exists(Path.Combine(destination, "safe", "ok.txt")));
        Assert.True(summary.BlockedEntries >= 5, $"blocked {summary.BlockedEntries}");
        var everything = Directory.EnumerateFiles(dir.Path, "*", SearchOption.AllDirectories).ToList();
        Assert.All(everything, f => Assert.StartsWith(destination, f));
        Assert.DoesNotContain(everything, f => Path.GetFileName(f).Contains("evil"));
        // Reserved / invalid Windows names are made safe instead of failing.
        Assert.True(File.Exists(Path.Combine(destination, "_con.txt")));
        Assert.True(File.Exists(Path.Combine(destination, "bad_name_.txt")));
    }

    [Fact]
    public void Links_in_tar_archives_are_never_extracted()
    {
        using var dir = new TempDir();
        var destination = dir.Combine("dest");

        var summary = TestData.Extract(Fixtures.Path("links.tar"), destination);

        Assert.True(File.Exists(Path.Combine(destination, "regular.txt")));
        Assert.False(File.Exists(Path.Combine(destination, "passwd-link")));
        Assert.False(File.Exists(Path.Combine(destination, "hard-link")));
        Assert.False(File.Exists(dir.Combine("tar-evil.txt")));
        Assert.True(summary.SkippedFiles + summary.BlockedEntries >= 3);
    }

    [Theory]
    [InlineData("../x.txt")]
    [InlineData("a/../../x.txt")]
    [InlineData("..\\x.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("C:/Windows/system.ini")]
    [InlineData("C:\\Windows\\system.ini")]
    [InlineData("")]
    [InlineData("a\0b")]
    public void Unsafe_paths_are_rejected(string entry)
    {
        using var dir = new TempDir();
        Assert.False(PathSafety.TryGetSafeDestination(dir.Path, entry, out _, out var reason));
        Assert.False(string.IsNullOrEmpty(reason));
    }

    [Theory]
    [InlineData("a/b/c.txt")]
    [InlineData("./a.txt")]
    [InlineData("dir\\file.txt")]
    [InlineData("a/./b.txt")]
    public void Safe_paths_resolve_inside_destination(string entry)
    {
        using var dir = new TempDir();
        Assert.True(PathSafety.TryGetSafeDestination(dir.Path, entry, out var full, out _));
        Assert.StartsWith(Path.GetFullPath(dir.Path), full);
    }

    [Theory]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("name.", "name")]
    [InlineData("a:b", "a_b")]
    [InlineData("what?*.txt", "what__.txt")]
    public void Segments_are_sanitized_for_Windows(string input, string expected)
    {
        Assert.Equal(expected, PathSafety.SanitizeSegment(input));
    }

    [Fact]
    public void T12_Unicode_and_special_characters_round_trip()
    {
        using var dir = new TempDir();
        var names = new[]
        {
            "रिपोर्ट हिंदी.txt", "报告 中文.docx", "تقرير.pdf", "Ünïcödé façade.csv", "emoji 😀 file.txt",
            "spaces   and  tabs.txt", "symbols #%&@!$^()[]{}=+,;'.txt", "very.many.dots.in.name.tar.txt",
        };
        foreach (var name in names)
        {
            dir.WriteText("Special/" + name, "content of " + name);
        }

        dir.WriteText("Special/पुस्तक फ़ोल्डर/नेस्टेड.txt", "nested");
        var zip = dir.Combine("special ü 文.zip");

        var created = TestData.Create(new[] { dir.Combine("Special") }, zip, password: "पासवर्ड🔒");
        Assert.Equal(names.Length + 1, created.ProcessedFiles);

        var listed = TestData.Service.List(zip).Entries.Select(e => e.Name).ToHashSet();
        Assert.All(names, n => Assert.Contains(n, listed));

        var output = dir.Combine("out");
        TestData.Extract(zip, output, "पासवर्ड🔒");
        Assert.Equal(TestData.HashTree(dir.Combine("Special")), TestData.HashTree(Path.Combine(output, "Special")));
    }

    [Theory]
    [InlineData("good name.txt", true)]
    [InlineData("", false)]
    [InlineData("a/b", false)]
    [InlineData("a\\b", false)]
    [InlineData("trailing.", false)]
    [InlineData("COM1", false)]
    [InlineData("star*.txt", false)]
    public void Rename_names_are_validated(string name, bool valid)
    {
        Assert.Equal(valid, PathSafety.IsValidEntryName(name, out _));
    }
}

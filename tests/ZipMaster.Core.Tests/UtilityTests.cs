using System.Text;
using ZipMaster.Core.Models;
using ZipMaster.Core.Persistence;
using ZipMaster.Core.Services;
using ZipMaster.Core.Utilities;

namespace ZipMaster.Core.Tests;

public class UtilityTests
{
    [Fact]
    public void Crc32_matches_reference_values()
    {
        Assert.Equal(0xCBF43926u, Crc32.Compute(Encoding.ASCII.GetBytes("123456789")));
        Assert.Equal(0u, Crc32.Compute(ReadOnlySpan<byte>.Empty));
        var data = TestData.Random(100_003);
        var whole = Crc32.Compute(data);
        var incremental = new Crc32();
        incremental.Update(data.AsSpan(0, 17));
        incremental.Update(data.AsSpan(17, 50_000));
        incremental.Update(data.AsSpan(50_017));
        Assert.Equal(whole, incremental.Value);
        var reference = new ICSharpCode.SharpZipLib.Checksum.Crc32();
        reference.Update(data);
        Assert.Equal((uint)reference.Value, whole);
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1023, "1,023 B")]
    [InlineData(1024, "1.00 KB")]
    [InlineData(1536, "1.50 KB")]
    [InlineData(10L * 1024 * 1024, "10.0 MB")]
    [InlineData(-1, "—")]
    public void Sizes_are_formatted_like_explorer(long bytes, string expected)
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        try
        {
            Assert.Equal(expected, SizeFormatter.Format(bytes));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Unique_names_are_generated()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("report.tar.gz", "x");
        Assert.Equal(dir.Combine("report (2).tar.gz"), FileNaming.GetUniqueFilePath(file));
        dir.WriteText("report (2).tar.gz", "x");
        Assert.Equal(dir.Combine("report (3).tar.gz"), FileNaming.GetUniqueFilePath(file));

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Assert.Equal("a/x.txt", FileNaming.MakeUnique("a/x.txt", used));
        Assert.Equal("a/x (2).txt", FileNaming.MakeUnique("a/X.txt", used));
    }

    [Theory]
    [InlineData("photo.jpg", true)]
    [InlineData("movie.MP4", true)]
    [InlineData("song.mp3", true)]
    [InlineData("deck.pptx", true)]
    [InlineData("sheet.xlsx", true)]
    [InlineData("letter.docx", true)]
    [InlineData("notes.txt", false)]
    [InlineData("data.csv", false)]
    [InlineData("legacy.doc", false)]
    [InlineData("tool.exe", false)]
    public void Already_compressed_types_are_recognised(string name, bool alreadyCompressed)
    {
        Assert.Equal(alreadyCompressed, CompressibilityAdvisor.Analyze(name).AlreadyCompressed);
    }

    [Fact]
    public void Advisor_explains_mixed_selections()
    {
        Assert.Null(CompressibilityAdvisor.SummaryFor(new[] { "a.txt", "b.csv" }));
        Assert.Contains("already compressed", CompressibilityAdvisor.SummaryFor(new[] { "a.jpg", "b.mp4" }));
        Assert.Contains("1 of 2", CompressibilityAdvisor.SummaryFor(new[] { "a.jpg", "b.txt" }));
    }

    [Theory]
    [InlineData("a.zip", ArchiveFormat.Zip)]
    [InlineData("a.tar.gz", ArchiveFormat.TarGz)]
    [InlineData("a.TGZ", ArchiveFormat.TarGz)]
    [InlineData("a.tar.bz2", ArchiveFormat.TarBz2)]
    [InlineData("a.txz", ArchiveFormat.TarXz)]
    [InlineData("a.7z", ArchiveFormat.SevenZip)]
    [InlineData("a.rar", ArchiveFormat.Rar)]
    [InlineData("a.gz", ArchiveFormat.GZip)]
    [InlineData("a.txt", ArchiveFormat.Unknown)]
    public void Format_from_extension(string name, ArchiveFormat expected)
    {
        Assert.Equal(expected, ArchiveFormatInfo.DetectFromExtension(name));
    }

    [Fact]
    public void Archive_names_are_suggested_and_never_overwrite()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("Report.docx", "x");
        Assert.Equal(dir.Combine("Report.zip"), ArchiveService.SuggestArchivePath(new[] { file }));
        dir.WriteText("Report.zip", "existing");
        Assert.Equal(dir.Combine("Report (2).zip"), ArchiveService.SuggestArchivePath(new[] { file }));

        var folder = dir.Combine("Photos");
        Directory.CreateDirectory(folder);
        Assert.Equal(dir.Combine("Photos.zip"), ArchiveService.SuggestArchivePath(new[] { folder }));

        var second = dir.WriteText("Other.txt", "y");
        var parentName = new DirectoryInfo(dir.Path).Name;
        Assert.Equal(dir.Combine(parentName + ".zip"), ArchiveService.SuggestArchivePath(new[] { file, second }));
    }

    [Fact]
    public void Name_without_archive_extension()
    {
        Assert.Equal("backup", ArchiveFormatInfo.NameWithoutArchiveExtension(@"C:\x\backup.tar.gz"));
        Assert.Equal("photos", ArchiveFormatInfo.NameWithoutArchiveExtension("photos.zip"));
    }

    [Fact]
    public void Settings_are_saved_and_loaded()
    {
        using var dir = new TempDir();
        var service = new SettingsService(dir.Path);
        service.Update(s =>
        {
            s.Theme = AppTheme.Dark;
            s.DefaultCompressionLevel = CompressionLevelOption.Maximum;
            s.DefaultOverwriteMode = OverwriteMode.Skip;
            s.DefaultExtractLocation = @"D:\Extracted";
            s.RememberRecentArchives = false;
        });

        var reloaded = new SettingsService(dir.Path).Current;
        Assert.Equal(AppTheme.Dark, reloaded.Theme);
        Assert.Equal(CompressionLevelOption.Maximum, reloaded.DefaultCompressionLevel);
        Assert.Equal(OverwriteMode.Skip, reloaded.DefaultOverwriteMode);
        Assert.Equal(@"D:\Extracted", reloaded.DefaultExtractLocation);
        Assert.False(reloaded.RememberRecentArchives);
        Assert.Contains("\"Dark\"", File.ReadAllText(service.FilePath));
    }

    [Fact]
    public void Damaged_settings_file_falls_back_to_defaults()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"), "{ not valid json");
        var service = new SettingsService(dir.Path);
        Assert.Equal(AppTheme.Light, service.Current.Theme);
        Assert.True(File.Exists(Path.Combine(dir.Path, "settings.json.damaged")));
    }

    [Fact]
    public void History_records_statistics_and_can_be_cleared()
    {
        using var dir = new TempDir();
        var remember = true;
        var history = new HistoryService(dir.Path, () => remember);
        var archive = dir.WriteText("a.zip", "zip");

        history.Record(new OperationSummary
        {
            Kind = OperationKind.Create, ArchivePath = archive, ProcessedFiles = 3, OriginalBytes = 1000, CompressedBytes = 400,
        });
        history.Record(new OperationSummary
        {
            Kind = OperationKind.Extract, ArchivePath = archive, DestinationPath = dir.Path, ProcessedFiles = 3, OriginalBytes = 1000,
        });
        history.AddRecentArchive(archive, ArchiveFormat.Zip);

        var reloaded = new HistoryService(dir.Path);
        Assert.Equal(1, reloaded.Statistics.ArchivesCreated);
        Assert.Equal(1, reloaded.Statistics.ArchivesExtracted);
        Assert.Equal(600, reloaded.Statistics.BytesSaved);
        Assert.Equal(2, reloaded.Operations.Count);
        Assert.Single(reloaded.RecentArchives);
        Assert.Single(reloaded.RecentExtractions);

        remember = false;
        history.ClearHistory(includeStatistics: true);
        history.AddRecentArchive(archive, ArchiveFormat.Zip);
        Assert.Empty(history.RecentArchives);
        Assert.Equal(0, history.Statistics.ArchivesCreated);
    }
}

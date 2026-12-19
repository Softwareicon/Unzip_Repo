using ZipMaster.Core.Models;

namespace ZipMaster.Core.Tests;

/// <summary>Test plan items 6 and 7.</summary>
public class EncryptionTests
{
    [Theory]
    [InlineData(ZipEncryptionMethod.Aes256, CompressionLevelOption.Normal)]
    [InlineData(ZipEncryptionMethod.Aes256, CompressionLevelOption.Store)]
    [InlineData(ZipEncryptionMethod.ZipCrypto, CompressionLevelOption.Normal)]
    [InlineData(ZipEncryptionMethod.ZipCrypto, CompressionLevelOption.Store)]
    public void T07_T06_Create_and_extract_encrypted_zip(ZipEncryptionMethod method, CompressionLevelOption level)
    {
        using var dir = new TempDir();
        dir.WriteText("Secret/plan.txt", TestData.Text());
        dir.WriteBytes("Secret/keys.bin", TestData.Random(30_000));
        Directory.CreateDirectory(dir.Combine("Secret", "empty"));
        var zip = dir.Combine("secret.zip");
        const string password = "Pa$$w0rd-ÄÖÜ";

        var created = TestData.Create(new[] { dir.Combine("Secret") }, zip, password, level, method);
        Assert.Equal(2, created.ProcessedFiles);

        var contents = TestData.Service.List(zip);
        Assert.True(contents.HasEncryptedEntries);
        Assert.All(contents.Entries.Where(e => !e.IsDirectory), e => Assert.True(e.IsEncrypted));

        var output = dir.Combine("out");
        var summary = TestData.Extract(zip, output, password);
        Assert.Equal(2, summary.ProcessedFiles);
        Assert.Equal(TestData.HashTree(dir.Combine("Secret")), TestData.HashTree(Path.Combine(output, "Secret")));

        var report = TestData.Service.TestAsync(zip, password).GetAwaiter().GetResult();
        Assert.True(report.IsHealthy, string.Join("; ", report.Problems));
    }

    [Fact]
    public void Missing_password_is_detected_before_writing_anything()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("a.txt", TestData.Text());
        var zip = dir.Combine("a.zip");
        TestData.Create(new[] { file }, zip, "secret");
        var output = dir.Combine("out");

        Assert.Throws<PasswordRequiredException>(() => TestData.Extract(zip, output));
        Assert.False(Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any());
        Assert.Throws<PasswordRequiredException>(() => TestData.Service.TestAsync(zip).GetAwaiter().GetResult());
    }

    [Theory]
    [InlineData(ZipEncryptionMethod.Aes256)]
    [InlineData(ZipEncryptionMethod.ZipCrypto)]
    public void Wrong_password_is_reported_and_leaves_no_files(ZipEncryptionMethod method)
    {
        using var dir = new TempDir();
        var file = dir.WriteText("a.txt", TestData.Text());
        var zip = dir.Combine("a.zip");
        TestData.Create(new[] { file }, zip, "right", encryption: method);
        var output = dir.Combine("out");

        Assert.Throws<WrongPasswordException>(() => TestData.Extract(zip, output, "wrong"));
        Assert.False(File.Exists(Path.Combine(output, "a.txt")));
        Assert.Empty(Directory.Exists(output) ? Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories) : Array.Empty<string>());
    }

    [Fact]
    public void File_names_stay_visible_in_encrypted_zip()
    {
        using var dir = new TempDir();
        var file = dir.WriteText("visible-name.txt", "x");
        var zip = dir.Combine("v.zip");
        TestData.Create(new[] { file }, zip, "pw");
        Assert.Equal("visible-name.txt", TestData.Service.List(zip).Entries.Single().Path);
    }

    [Theory]
    [InlineData("sample-7zip-aes.zip")]
    [InlineData("sample-infozip-zipcrypto.zip")]
    [InlineData("sample-encrypted.7z")]
    [InlineData("sample-encrypted.rar")]
    public void Encrypted_archives_made_by_other_tools_extract(string fixture)
    {
        var path = Fixtures.Path(fixture);
        using var dir = new TempDir();

        var summary = TestData.Extract(path, dir.Path, Fixtures.Password);

        Assert.Equal(4, summary.ProcessedFiles);
        Fixtures.AssertMatchesManifest(dir.Path);
    }

    [Theory]
    [InlineData("sample-7zip-aes.zip")]
    [InlineData("sample-encrypted.7z")]
    [InlineData("sample-encrypted.rar")]
    public void Encrypted_archives_made_by_other_tools_reject_wrong_password(string fixture)
    {
        using var dir = new TempDir();
        Assert.ThrowsAny<ZipMasterException>(() => TestData.Extract(Fixtures.Path(fixture), dir.Path, "not-the-password"));
    }
}

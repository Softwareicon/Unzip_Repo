using System.Security.Cryptography;
using System.Text;
using ZipMaster.Core.Models;
using ZipMaster.Core.Services;

namespace ZipMaster.Core.Tests;

/// <summary>A temporary folder that is deleted after each test.</summary>
public sealed class TempDir : IDisposable
{
    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zm-tests-" + Guid.NewGuid().ToString("N")[..10]);
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Combine(params string[] parts) => System.IO.Path.Combine(new[] { Path }.Concat(parts).ToArray());

    public string WriteText(string relative, string content)
    {
        var full = Combine(relative.Split('/'));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content, Encoding.UTF8);
        return full;
    }

    public string WriteBytes(string relative, byte[] content)
    {
        var full = Combine(relative.Split('/'));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, content);
        return full;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

public static class TestData
{
    public static readonly ArchiveService Service = new();

    /// <summary>Highly compressible text.</summary>
    public static string Text(int repeat = 500) =>
        string.Concat(Enumerable.Repeat("The quick brown fox jumps over the lazy dog. 0123456789\n", repeat));

    /// <summary>Incompressible random bytes (deterministic).</summary>
    public static byte[] Random(int length, int seed = 42)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    public static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    /// <summary>Relative path → SHA-256 for every file under <paramref name="root"/>.</summary>
    public static Dictionary<string, string> HashTree(string root) =>
        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .ToDictionary(f => System.IO.Path.GetRelativePath(root, f).Replace('\\', '/'), Sha256);

    public static OperationSummary Create(IReadOnlyList<string> sources, string destination, string? password = null,
        CompressionLevelOption level = CompressionLevelOption.Normal, ZipEncryptionMethod encryption = ZipEncryptionMethod.Aes256,
        bool preserve = true, ArchiveFormat format = ArchiveFormat.Zip) =>
        Service.CreateAsync(new CreateArchiveRequest
        {
            SourcePaths = sources,
            DestinationPath = destination,
            Password = password,
            Level = level,
            Encryption = encryption,
            PreserveFolderStructure = preserve,
            Format = format,
            CollectEntryResults = true,
        }).GetAwaiter().GetResult();

    public static OperationSummary Extract(string archive, string destination, string? password = null,
        OverwriteMode mode = OverwriteMode.Overwrite, IReadOnlyCollection<string>? selected = null, string? relativeRoot = null,
        Func<FileConflict, ConflictResolution>? resolver = null, bool preserve = true) =>
        Service.ExtractAsync(new ExtractRequest
        {
            ArchivePath = archive,
            DestinationDirectory = destination,
            Password = password,
            OverwriteMode = mode,
            SelectedEntries = selected,
            RelativeRoot = relativeRoot,
            ConflictResolver = resolver,
            PreserveFolderStructure = preserve,
        }).GetAwaiter().GetResult();
}

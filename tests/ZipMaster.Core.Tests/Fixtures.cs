using System.Text.Json;

namespace ZipMaster.Core.Tests;

/// <summary>Archives produced by reference tools (see build/make_fixtures.py).</summary>
public static class Fixtures
{
    public const string Password = "Fixture#1";

    public static string Path(string name) => System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    public static Dictionary<string, string> Manifest()
    {
        var json = File.ReadAllText(Path("manifest.json"));
        return JsonSerializer.Deserialize<Dictionary<string, string>>(json)!;
    }

    /// <summary>Checks that <paramref name="root"/> contains exactly the fixture files with the expected SHA-256 hashes.</summary>
    public static void AssertMatchesManifest(string root)
    {
        var expected = Manifest();
        var actual = TestData.HashTree(root);
        Assert.Equal(expected.OrderBy(k => k.Key, StringComparer.Ordinal), actual.OrderBy(k => k.Key, StringComparer.Ordinal));
    }
}

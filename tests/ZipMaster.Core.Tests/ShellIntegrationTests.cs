using ZipMaster.Core.Shell;

namespace ZipMaster.Core.Tests;

/// <summary>
/// Test plan items 15 and 16 — the parts that can be automated on any OS: command lines used by
/// File Explorer, merging of multi-selections, and consistency between the app's registration and the
/// installer script. The registry itself is verified on Windows (docs/MANUAL_TEST_CHECKLIST.md).
/// </summary>
public class ShellIntegrationTests
{
    [Theory]
    [InlineData("--add-to-zip", StartupAction.AddToZip)]
    [InlineData("--compress", StartupAction.Compress)]
    [InlineData("--create", StartupAction.Create)]
    [InlineData("--extract-here", StartupAction.ExtractHere)]
    [InlineData("--extract-folder", StartupAction.ExtractToFolder)]
    [InlineData("--open", StartupAction.Open)]
    [InlineData("--test", StartupAction.Test)]
    [InlineData("--register-shell", StartupAction.RegisterShell)]
    [InlineData("--unregister-shell", StartupAction.UnregisterShell)]
    public void Explorer_command_lines_are_parsed(string verb, StartupAction expected)
    {
        var options = CommandLineOptions.Parse(new[] { verb, @"C:\Users\me\My Files\report.docx" });
        Assert.Equal(expected, options.Action);
        if (expected is not (StartupAction.RegisterShell or StartupAction.UnregisterShell))
        {
            Assert.Equal(@"C:\Users\me\My Files\report.docx", Assert.Single(options.Paths));
        }
    }

    [Fact]
    public void Double_clicking_an_archive_opens_it()
    {
        using var dir = new TempDir();
        var zip = dir.WriteText("x.zip", "not really");
        Assert.Equal(StartupAction.Open, CommandLineOptions.Parse(new[] { zip }).Action);
        var txt = dir.WriteText("x.txt", "x");
        Assert.Equal(StartupAction.Create, CommandLineOptions.Parse(new[] { txt }).Action);
        Assert.Equal(StartupAction.None, CommandLineOptions.Parse(Array.Empty<string>()).Action);
    }

    [Fact]
    public void Flags_are_parsed()
    {
        var options = CommandLineOptions.Parse(new[] { "--register-shell", "--associate", "--quiet" });
        Assert.True(options.Associate);
        Assert.True(options.Quiet);
        Assert.False(options.IsHeadless);
        Assert.True(CommandLineOptions.Parse(new[] { "--extract-here", "a.zip" }).IsHeadless);
        Assert.True(CommandLineOptions.Parse(new[] { "--add-to-zip", "a.txt" }).IsBatchable);
        Assert.False(CommandLineOptions.Parse(new[] { "--open", "a.zip" }).IsBatchable);
    }

    [Fact]
    public void Multi_selection_from_explorer_is_merged_into_one_batch()
    {
        // Explorer starts one process per selected file; here each "process" is a thread.
        ShellBatchCoordinator.QuietPeriod = TimeSpan.FromMilliseconds(1500);
        var suffix = "-test-" + Guid.NewGuid().ToString("N")[..6];
        var results = new IReadOnlyList<string>?[4];
        var threads = Enumerable.Range(0, 4).Select(i => new Thread(() =>
        {
            Thread.Sleep(i * 150);
            results[i] = ShellBatchCoordinator.Coordinate(StartupAction.AddToZip, new[] { $"file{i}.txt" }, suffix);
        })).ToList();

        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());

        var leaders = results.Where(r => r is not null).ToList();
        var leader = Assert.Single(leaders);
        Assert.Equal(new[] { "file0.txt", "file1.txt", "file2.txt", "file3.txt" }, leader!.OrderBy(x => x).ToArray());
    }

    [Fact]
    public void Installer_registers_every_menu_command_of_the_application()
    {
        var iss = File.ReadAllText(Fixtures.Path("ZIPMASTER.iss"));
        foreach (var (root, commands) in new[] { ("*", ShellLayout.FileCommands), ("Directory", ShellLayout.FolderCommands) })
        {
            foreach (var command in commands)
            {
                var key = $@"Software\Classes\{root}\shell\ZIPMASTER\shell\{command.Key}";
                Assert.Contains($"Subkey: \"{key}\"; ValueType: string; ValueName: \"MUIVerb\"; ValueData: \"{command.Text}\"", iss);
                Assert.Contains($"Subkey: \"{key}\\command\"; ValueType: string; ValueName: \"\"; ValueData: \"\"\"{{app}}\\{{#MyAppExeName}}\"\" {command.Argument} \"\"%1\"\"\"", iss);
                if (command.ArchivesOnly)
                {
                    Assert.Contains($"Subkey: \"{key}\"; ValueType: string; ValueName: \"AppliesTo\"", iss);
                }
            }
        }

        foreach (var extension in ShellLayout.ArchiveExtensions)
        {
            Assert.Contains($@"Software\Classes\{extension}\OpenWithProgids", iss);
            Assert.Contains($"System.FileName:\"\"*{extension}\"\"", iss);
            Assert.Contains($"ValueName: \"{extension}\"; ValueData: \"{ShellLayout.ProgId}\"", iss);
        }

        Assert.Contains("--unregister-shell", iss);
        Assert.Contains("uninsdeletekey", iss);
        Assert.Contains("Flags: unchecked", iss); // file associations require the user's consent
    }

    [Fact]
    public void Menu_command_lines_quote_paths()
    {
        var line = ShellLayout.CommandLine(@"C:\Program Files\ZIPMASTER\ZIPMASTER.exe", "--extract-here");
        Assert.Equal("\"C:\\Program Files\\ZIPMASTER\\ZIPMASTER.exe\" --extract-here \"%1\"", line);
        Assert.Contains("System.FileName:\"*.zip\" OR", ShellLayout.AppliesToArchives);
    }
}

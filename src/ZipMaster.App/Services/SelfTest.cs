using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using ZipMaster.App.ViewModels;
using ZipMaster.App.Views;
using ZipMaster.App.Views.Dialogs;
using ZipMaster.Core.Models;
using ZipMaster.Core.Services;
using ZipMaster.Core.Shell;

namespace ZipMaster.App.Services;

/// <summary>
/// <c>ZIPMASTER.exe --self-test [report.txt]</c>: loads every window, page and dialog in both themes,
/// records XAML/binding errors and runs a real compress → list → extract → verify cycle.
/// Used for automated UI smoke testing and support diagnostics. Exit code 0 = all passed.
/// </summary>
internal static class SelfTest
{
    private sealed class BindingErrorListener : TraceListener
    {
        public List<string> Errors { get; } = new();
        public override void Write(string? message) { }

        public override void WriteLine(string? message)
        {
            if (message is not null)
            {
                Errors.Add(message);
            }
        }
    }

    public static async Task<int> RunAsync(string? reportPath)
    {
        reportPath ??= Path.Combine(AppPaths.LogsFolder, "selftest.txt");
        var report = new StringBuilder();
        var failures = 0;
        var listener = new BindingErrorListener();
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Listeners.Add(listener);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        PresentationTraceSources.ResourceDictionarySource.Listeners.Add(listener);
        PresentationTraceSources.ResourceDictionarySource.Switch.Level = SourceLevels.Warning;

        void Check(string name, Action action)
        {
            try
            {
                action();
                Pump();
                report.AppendLine("PASS  " + name);
            }
            catch (Exception ex)
            {
                failures++;
                report.AppendLine("FAIL  " + name + ": " + ex);
            }
        }

        report.AppendLine($"ZIPMASTER self-test {DateTime.Now:u}");
        report.AppendLine(System.Runtime.InteropServices.RuntimeInformation.OSDescription);

        MainViewModel? vm = null;
        MainWindow? window = null;
        Check("Create main window", () =>
        {
            vm = new MainViewModel();
            window = new MainWindow(vm) { WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0, ShowActivated = false };
            window.Show();
        });

        foreach (var theme in new[] { AppTheme.Light, AppTheme.Dark, AppTheme.Light })
        {
            Check($"Apply {theme} theme", () => AppServices.Theme.Apply(theme));
            if (vm is null || window is null)
            {
                break;
            }

            foreach (var kind in Enum.GetValues<PageKind>())
            {
                Check($"Page {kind} ({theme})", () =>
                {
                    vm.Navigate(kind);
                    window.UpdateLayout();
                });
            }
        }

        Check("Splash window", () => ShowAndClose(new SplashWindow()));
        Check("Progress window", () =>
        {
            var progressVm = new ProgressViewModel("Self-test", "test.zip");
            progressVm.Report(new OperationProgress { Operation = "Testing", CurrentFile = "a.txt", TotalFiles = 2, CompletedFiles = 1, TotalBytes = 100, ProcessedBytes = 50, DataBytes = 50, Elapsed = TimeSpan.FromSeconds(2) });
            var progress = new ProgressWindow(progressVm);
            progress.Show();
            Pump();
            progressVm.ShowSummary(new OperationSummary { Kind = OperationKind.Create, Title = "Done", OriginalBytes = 1000, CompressedBytes = 400, ProcessedFiles = 2 });
            Pump();
            progress.Close();
        });
        Check("Message dialog", () => ShowAndClose(new MessageDialog("Heading", "Message", MessageKind.Warning,
            new[] { new DialogButton("OK", "ok", IsAccent: true) }, "Details")));
        Check("Password dialog", () => ShowAndClose(new PasswordDialog("test.zip", previousAttemptFailed: true)));
        Check("Input dialog", () => ShowAndClose(new InputDialog("Rename", "Enter a name", "file.txt", "Rename", null)));
        Check("Conflict dialog", () => ShowAndClose(new ConflictDialog(new FileConflict
        {
            EntryPath = "a.txt", ExistingPath = Path.Combine(Path.GetTempPath(), "a.txt"), ExistingSize = 10,
            ExistingModified = DateTime.Now, NewSize = 20, NewModified = DateTime.Now,
        })));

        // Real engine round trip inside the packaged application.
        var temp = Path.Combine(Path.GetTempPath(), "zipmaster-selftest-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(Path.Combine(temp, "src", "sub"));
            File.WriteAllText(Path.Combine(temp, "src", "hello.txt"), string.Concat(Enumerable.Repeat("Hello ZIPMASTER! ", 2000)));
            File.WriteAllBytes(Path.Combine(temp, "src", "sub", "data.bin"), Enumerable.Range(0, 50_000).Select(i => (byte)(i * 7)).ToArray());
            var archive = Path.Combine(temp, "test.zip");
            var summary = await AppServices.Archives.CreateAsync(new CreateArchiveRequest
            {
                SourcePaths = new[] { Path.Combine(temp, "src") },
                DestinationPath = archive,
                Password = "Secret#123",
            });
            var contents = await AppServices.Archives.ListAsync(archive, "Secret#123");
            var extracted = await AppServices.Archives.ExtractAsync(new ExtractRequest
            {
                ArchivePath = archive,
                DestinationDirectory = Path.Combine(temp, "out"),
                Password = "Secret#123",
                OverwriteMode = OverwriteMode.Overwrite,
            });
            var same = File.ReadAllText(Path.Combine(temp, "out", "src", "hello.txt")) == File.ReadAllText(Path.Combine(temp, "src", "hello.txt"));
            if (!same || extracted.ProcessedFiles != 2 || contents.FileCount != 2 || summary.ProcessedFiles != 2)
            {
                failures++;
                report.AppendLine("FAIL  Engine round trip: unexpected result");
            }
            else
            {
                report.AppendLine($"PASS  Engine round trip (AES-256, {summary.CompressedBytes} bytes)");
            }
        }
        catch (Exception ex)
        {
            failures++;
            report.AppendLine("FAIL  Engine round trip: " + ex);
        }
        finally
        {
            try
            {
                Directory.Delete(temp, recursive: true);
            }
            catch (Exception)
            {
            }
        }

        window?.Close();
        Pump();

        report.AppendLine();
        report.AppendLine($"Binding / resource warnings: {listener.Errors.Count}");
        foreach (var error in listener.Errors.Distinct().Take(200))
        {
            report.AppendLine("  " + error);
        }

        report.AppendLine(failures == 0 ? "RESULT: PASSED" : $"RESULT: FAILED ({failures})");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath))!);
        await File.WriteAllTextAsync(reportPath, report.ToString());
        return failures == 0 ? 0 : 1;
    }

    private static void ShowAndClose(Window window)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = 0;
        window.Top = 0;
        window.ShowActivated = false;
        window.Show();
        Pump();
        window.Close();
    }

    /// <summary>Lets layout, data binding and rendering run.</summary>
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}

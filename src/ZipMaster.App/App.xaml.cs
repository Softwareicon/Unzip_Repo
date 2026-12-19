using System.IO;
using System.Windows;
using System.Windows.Threading;
using ZipMaster.App.Services;
using ZipMaster.App.ViewModels;
using ZipMaster.App.Views;
using ZipMaster.App.Views.Dialogs;
using ZipMaster.Core.Models;
using ZipMaster.Core.Services;
using ZipMaster.Core.Shell;

namespace ZipMaster.App;

public partial class App : Application
{
    // Lets the installer detect a running copy (Inno Setup "AppMutex").
    private Mutex? _runningMutex;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            AppLog.Error(args.ExceptionObject as Exception ?? new Exception("Unknown error"), "Unhandled exception");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppLog.Error(args.Exception, "Unobserved task exception");
            args.SetObserved();
        };

        try
        {
            _runningMutex = new Mutex(false, "ZIPMASTER.Running");
        }
        catch (Exception)
        {
            // Not essential.
        }

        CommandLineOptions options;
        try
        {
            AppServices.Initialize();
            options = CommandLineOptions.Parse(e.Args);
            AppServices.Theme.Apply(AppServices.Settings.Current.Theme);
            AppLog.Info($"ZIPMASTER started. Arguments: {string.Join(' ', e.Args)}");
        }
        catch (Exception ex)
        {
            MessageBox.Show("ZIPMASTER could not start:\n\n" + ex.Message, "ZIPMASTER", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        try
        {
            switch (options.Action)
            {
                case StartupAction.RegisterShell:
                    Shutdown(RunQuietly(() => AppServices.Shell.Register(options.Associate)));
                    return;
                case StartupAction.UnregisterShell:
                    Shutdown(RunQuietly(AppServices.Shell.Unregister));
                    return;
                case StartupAction.SelfTest:
                    Shutdown(await SelfTest.RunAsync(options.Paths.FirstOrDefault()));
                    return;
            }

            var paths = options.Paths;
            if (options.IsBatchable)
            {
                var collected = ShellBatchCoordinator.Coordinate(options.Action, paths);
                if (collected is null)
                {
                    Shutdown(0); // another ZIPMASTER process is handling the selection
                    return;
                }

                paths = collected;
            }

            if (options.IsHeadless)
            {
                await RunHeadlessAsync(options.Action, paths);
                Shutdown(0);
                return;
            }

            await ShowMainWindowAsync(options.Action, paths);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "Startup");
            MessageBox.Show("ZIPMASTER could not start:\n\n" + ex.Message, "ZIPMASTER", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static int RunQuietly(Action action)
    {
        try
        {
            action();
            return 0;
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "Shell registration");
            return 1;
        }
    }

    private static async Task RunHeadlessAsync(StartupAction action, IReadOnlyList<string> paths)
    {
        var workflows = AppServices.Workflows;
        switch (action)
        {
            case StartupAction.AddToZip:
                await workflows.AddToZipFromShellAsync(paths);
                break;
            case StartupAction.ExtractHere:
                await workflows.ExtractFromShellAsync(paths, toNewFolder: false);
                break;
            case StartupAction.ExtractToFolder:
                await workflows.ExtractFromShellAsync(paths, toNewFolder: true);
                break;
            case StartupAction.Test:
                foreach (var path in paths.Where(File.Exists))
                {
                    await workflows.TestAsync(path, null);
                }

                break;
        }
    }

    private async Task ShowMainWindowAsync(StartupAction action, IReadOnlyList<string> paths)
    {
        SplashWindow? splash = null;
        if (AppServices.Settings.Current.ShowSplashScreen && action == StartupAction.None)
        {
            splash = new SplashWindow();
            splash.Show();
        }

        var started = DateTime.UtcNow;
        splash?.SetStatus("Loading settings…");
        var viewModel = new MainViewModel();
        var window = new MainWindow(viewModel);
        MainWindow = window;

        if (splash is not null)
        {
            splash.SetStatus("Preparing workspace…");
            var remaining = TimeSpan.FromMilliseconds(1300) - (DateTime.UtcNow - started);
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining);
            }
        }

        window.Show();
        splash?.Close();
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Activate();

        switch (action)
        {
            case StartupAction.Open when paths.Count > 0:
                await viewModel.OpenArchiveAsync(paths[0]);
                break;
            case StartupAction.Create:
                viewModel.StartCreate(paths);
                break;
            case StartupAction.Compress:
                viewModel.StartCompress(paths);
                break;
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error(e.Exception, "UI thread");
        e.Handled = true;
        try
        {
            var message = e.Exception is ZipMasterException
                ? e.Exception.Message
                : "An unexpected error occurred. Your files were not changed.\n\n" + e.Exception.Message;
            AppServices.Dialogs.ShowMessage("Something went wrong", message, MessageKind.Error,
                AppLog.CurrentLogFile is { } log ? "Details were written to " + log : null);
        }
        catch (Exception)
        {
            MessageBox.Show(e.Exception.Message, "ZIPMASTER", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _runningMutex?.Dispose();
        base.OnExit(e);
    }
}

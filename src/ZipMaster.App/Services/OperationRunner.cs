using System.Windows;
using ZipMaster.App.ViewModels;
using ZipMaster.App.Views;
using ZipMaster.Core.Models;
using ZipMaster.Core.Services;

namespace ZipMaster.App.Services;

/// <summary>Result of running an operation through the progress window.</summary>
public sealed class OperationOutcome<T>
{
    public T? Result { get; init; }
    public Exception? Error { get; init; }
    public bool Cancelled { get; init; }
    public bool Succeeded => Result is not null && Error is null && !Cancelled;

    /// <summary>True when the operation needs a (different) password; the caller asks and retries.</summary>
    public bool NeedsPassword => Error is PasswordRequiredException or WrongPasswordException;
}

/// <summary>
/// Runs an archive operation on a background thread while a progress window shows live progress,
/// keeps the UI responsive and lets the user cancel at any time.
/// </summary>
public sealed class OperationRunner
{
    public Task<OperationOutcome<T>> RunAsync<T>(
        string title,
        string subtitle,
        Func<IProgress<OperationProgress>, CancellationToken, Task<T>> work,
        Action<ProgressViewModel, T> showResult,
        Func<T, bool>? autoClose = null)
        where T : class
    {
        var completion = new TaskCompletionSource<OperationOutcome<T>>();
        var viewModel = new ProgressViewModel(title, subtitle);
        var window = new ProgressWindow(viewModel);
        AppServices.Theme.Attach(window);

        var owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible && w is not ProgressWindow)
                    ?? (Application.Current.MainWindow is { IsVisible: true } main ? main : null);
        if (owner is not null)
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            window.ShowInTaskbar = true;
        }

        var cts = new CancellationTokenSource();
        viewModel.CancelRequested += () => cts.Cancel();
        var progress = new Progress<OperationProgress>(viewModel.Report);
        OperationOutcome<T>? outcome = null;

        window.Loaded += async (_, _) =>
        {
            try
            {
                var result = await work(progress, cts.Token);
                outcome = new OperationOutcome<T> { Result = result };
                showResult(viewModel, result);
                if (autoClose?.Invoke(result) == true)
                {
                    window.CloseWhenDone();
                }
            }
            catch (OperationCanceledException)
            {
                outcome = new OperationOutcome<T> { Cancelled = true };
                viewModel.ShowCancelled();
                window.CloseWhenDone();
            }
            catch (Exception ex) when (ex is PasswordRequiredException or WrongPasswordException)
            {
                outcome = new OperationOutcome<T> { Error = ex };
                viewModel.ShowError(ex);
                window.CloseWhenDone();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, title);
                outcome = new OperationOutcome<T> { Error = ex };
                viewModel.ShowError(ex);
            }
        };

        window.Closed += (_, _) =>
        {
            cts.Dispose();
            completion.TrySetResult(outcome ?? new OperationOutcome<T> { Cancelled = true });
        };

        window.Show();
        if (owner is not null)
        {
            owner.IsEnabled = false;
            window.Closed += (_, _) =>
            {
                owner.IsEnabled = true;
                owner.Activate();
            };
        }

        return completion.Task;
    }
}

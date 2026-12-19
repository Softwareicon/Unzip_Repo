using System.ComponentModel;
using System.Windows;
using ZipMaster.App.ViewModels;

namespace ZipMaster.App.Views;

public partial class ProgressWindow : Window
{
    public ProgressWindow(ProgressViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        ViewModel = viewModel;
        viewModel.CloseRequested += () =>
        {
            if (!viewModel.IsRunning)
            {
                Close();
            }
        };
    }

    public ProgressViewModel ViewModel { get; }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Closing the window while work is running means "cancel"; the window closes when the work stops.
        if (ViewModel.IsRunning)
        {
            e.Cancel = true;
            if (ViewModel.CancelCommand.CanExecute(null))
            {
                ViewModel.CancelCommand.Execute(null);
            }
        }

        base.OnClosing(e);
    }

    /// <summary>Closes the window programmatically once the operation has finished.</summary>
    public void CloseWhenDone()
    {
        if (!ViewModel.IsRunning)
        {
            Close();
        }
    }
}

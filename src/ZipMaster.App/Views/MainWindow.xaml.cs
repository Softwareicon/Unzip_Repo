using System.Windows;
using ZipMaster.App.Services;
using ZipMaster.App.ViewModels;

namespace ZipMaster.App.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        AppServices.Theme.Attach(this);
    }
}

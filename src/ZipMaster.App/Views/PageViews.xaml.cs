using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace ZipMaster.App.Views;

// Code-behind for the page views. All behaviour lives in the view models (MVVM);
// these classes only load their XAML.

public partial class HomeView : UserControl
{
    public HomeView() => InitializeComponent();
}

public partial class CreateArchiveView : UserControl
{
    public CreateArchiveView() => InitializeComponent();
}

public partial class CompressFilesView : UserControl
{
    public CompressFilesView() => InitializeComponent();
}

public partial class ExtractView : UserControl
{
    public ExtractView() => InitializeComponent();
}

public partial class RecentFilesView : UserControl
{
    public RecentFilesView() => InitializeComponent();
}

public partial class HistoryView : UserControl
{
    public HistoryView() => InitializeComponent();
}

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();
}

public partial class HelpView : UserControl
{
    public HelpView() => InitializeComponent();
}

public partial class AboutView : UserControl
{
    public AboutView() => InitializeComponent();
}

public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();
        VersionText.Text = "Version " + (Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0");
    }

    public void SetStatus(string text) => StatusText.Text = text;
}

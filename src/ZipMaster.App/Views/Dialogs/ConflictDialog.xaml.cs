using System.IO;
using System.Windows;
using ZipMaster.Core.Models;
using ZipMaster.Core.Utilities;

namespace ZipMaster.App.Views.Dialogs;

public partial class ConflictDialog : Window
{
    public ConflictDialog(FileConflict conflict)
    {
        InitializeComponent();
        FileNameText.Text = Path.GetFileName(conflict.ExistingPath) + "  ·  " + Path.GetDirectoryName(conflict.ExistingPath);
        ExistingSize.Text = SizeFormatter.Format(conflict.ExistingSize);
        ExistingDate.Text = "Modified " + conflict.ExistingModified.ToString("g");
        NewSize.Text = conflict.NewSize >= 0 ? SizeFormatter.Format(conflict.NewSize) : "Size unknown";
        NewDate.Text = conflict.NewModified is { } modified ? "Modified " + modified.ToString("g") : "Date unknown";
        Closing += (_, _) =>
        {
            if (DialogResult != true)
            {
                Decision = ConflictDecision.Cancel;
            }
        };
    }

    public ConflictDecision Decision { get; private set; } = ConflictDecision.Cancel;

    public bool ApplyToAllChecked => ApplyToAll.IsChecked == true;

    private void Finish(ConflictDecision decision)
    {
        Decision = decision;
        DialogResult = true;
    }

    private void OnReplace(object sender, RoutedEventArgs e) => Finish(ConflictDecision.Overwrite);
    private void OnSkip(object sender, RoutedEventArgs e) => Finish(ConflictDecision.Skip);
    private void OnKeepBoth(object sender, RoutedEventArgs e) => Finish(ConflictDecision.KeepBoth);

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        Decision = ConflictDecision.Cancel;
        DialogResult = false;
    }
}

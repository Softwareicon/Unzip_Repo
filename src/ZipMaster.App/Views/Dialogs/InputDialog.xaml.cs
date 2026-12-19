using System.IO;
using System.Windows;

namespace ZipMaster.App.Views.Dialogs;

public partial class InputDialog : Window
{
    private readonly Func<string, string?>? _validate;

    public InputDialog(string title, string prompt, string initialValue, string okText, Func<string, string?>? validate)
    {
        InitializeComponent();
        Title = title;
        HeadingText.Text = title;
        PromptText.Text = prompt;
        OkButton.Content = okText;
        Input.Text = initialValue;
        _validate = validate;

        Loaded += (_, _) =>
        {
            Input.Focus();
            // Select the name without its extension, as Explorer does when renaming.
            var extension = Path.GetExtension(initialValue);
            Input.Select(0, extension.Length > 0 && extension.Length < initialValue.Length
                ? initialValue.Length - extension.Length
                : initialValue.Length);
        };
    }

    public string Value => Input.Text.Trim();

    private void OnOk(object sender, RoutedEventArgs e)
    {
        var error = _validate?.Invoke(Value);
        if (!string.IsNullOrEmpty(error))
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        DialogResult = true;
    }
}

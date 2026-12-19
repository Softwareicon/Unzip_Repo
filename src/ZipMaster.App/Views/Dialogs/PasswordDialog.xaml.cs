using System.Windows;

namespace ZipMaster.App.Views.Dialogs;

public partial class PasswordDialog : Window
{
    public PasswordDialog(string archiveName, bool previousAttemptFailed)
    {
        InitializeComponent();
        MessageText.Text = $"\"{archiveName}\" is protected with a password. Enter it to continue.";
        if (previousAttemptFailed)
        {
            HeadingText.Text = "Incorrect password";
            ErrorText.Text = "The password you entered is not correct. Check Caps Lock and try again.";
            ErrorBanner.Visibility = Visibility.Visible;
        }
    }

    public string Password => ShowPassword.IsChecked == true ? PlainInput.Text : PasswordInput.Password;

    private void OnShowPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (ShowPassword.IsChecked == true)
        {
            PlainInput.Text = PasswordInput.Password;
            PasswordInput.Visibility = Visibility.Collapsed;
            PlainInput.Visibility = Visibility.Visible;
            PlainInput.Focus();
            PlainInput.CaretIndex = PlainInput.Text.Length;
        }
        else
        {
            PasswordInput.Password = PlainInput.Text;
            PlainInput.Visibility = Visibility.Collapsed;
            PasswordInput.Visibility = Visibility.Visible;
            PasswordInput.Focus();
        }
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(Password))
        {
            ErrorText.Text = "Please enter the password.";
            ErrorBanner.Visibility = Visibility.Visible;
            return;
        }

        DialogResult = true;
    }
}

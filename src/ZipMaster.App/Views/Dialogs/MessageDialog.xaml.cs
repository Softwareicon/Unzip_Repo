using System.Windows;
using System.Windows.Controls;

namespace ZipMaster.App.Views.Dialogs;

public enum MessageKind
{
    Info,
    Success,
    Warning,
    Error,
    Question,
}

/// <summary>A button shown in a <see cref="MessageDialog"/>.</summary>
public sealed record DialogButton(string Text, string Result, bool IsAccent = false, bool IsCancel = false, bool IsDefault = false);

/// <summary>Themed replacement for MessageBox.</summary>
public partial class MessageDialog : Window
{
    public MessageDialog(string heading, string message, MessageKind kind, IReadOnlyList<DialogButton> buttons, string? details = null)
    {
        InitializeComponent();
        HeadingText.Text = heading;
        MessageText.Text = message;
        MessageText.Visibility = string.IsNullOrWhiteSpace(message) ? Visibility.Collapsed : Visibility.Visible;

        if (!string.IsNullOrWhiteSpace(details))
        {
            DetailsBox.Text = details;
            DetailsBox.Visibility = Visibility.Visible;
        }

        var (glyph, foreground, background) = kind switch
        {
            MessageKind.Success => ("\uE73E", "Brush.Success", "Brush.SuccessSubtle"),
            MessageKind.Warning => ("\uE7BA", "Brush.Warning", "Brush.WarningSubtle"),
            MessageKind.Error => ("\uE783", "Brush.Error", "Brush.ErrorSubtle"),
            MessageKind.Question => ("\uE9CE", "Brush.AccentText", "Brush.AccentSubtle"),
            _ => ("\uE946", "Brush.Info", "Brush.InfoSubtle"),
        };
        IconGlyph.Text = glyph;
        IconGlyph.SetResourceReference(TextBlock.ForegroundProperty, foreground);
        IconBorder.SetResourceReference(Border.BackgroundProperty, background);

        foreach (var definition in buttons)
        {
            var button = new Button
            {
                Content = definition.Text,
                MinWidth = 96,
                Margin = new Thickness(8, 0, 0, 0),
                IsDefault = definition.IsDefault,
                IsCancel = definition.IsCancel,
            };
            if (definition.IsAccent)
            {
                button.SetResourceReference(StyleProperty, "Button.Accent");
            }

            button.Click += (_, _) =>
            {
                Result = definition.Result;
                DialogResult = !definition.IsCancel;
            };
            ButtonPanel.Children.Add(button);
        }
    }

    /// <summary>The <see cref="DialogButton.Result"/> of the button that was clicked (null when closed).</summary>
    public string? Result { get; private set; }
}

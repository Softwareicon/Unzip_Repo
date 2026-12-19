using System.IO;
using System.Windows;
using Microsoft.Win32;
using ZipMaster.App.Views.Dialogs;
using ZipMaster.Core.Models;

namespace ZipMaster.App.Services;

/// <summary>All file pickers and dialogs used by the view models.</summary>
public interface IDialogService
{
    IReadOnlyList<string> PickFiles(string title, string filter = "All files (*.*)|*.*", bool multiple = true);
    string? PickArchive(string title = "Open archive");
    string? PickFolder(string title, string? initialFolder = null);
    IReadOnlyList<string> PickFolders(string title);
    string? PickSaveArchive(string suggestedPath);
    void ShowMessage(string heading, string message, MessageKind kind = MessageKind.Info, string? details = null);
    bool Confirm(string heading, string message, string confirmText = "OK", bool destructive = false);
    string? Choose(string heading, string message, MessageKind kind, params DialogButton[] buttons);
    string? AskPassword(string archivePath, bool previousAttemptFailed);
    string? AskText(string title, string prompt, string initialValue, string okText, Func<string, string?>? validate = null);
    ConflictResolution AskConflict(FileConflict conflict);
    void ShowError(Exception ex, string heading = "Something went wrong");
}

public sealed class DialogService : IDialogService
{
    private static Window? Owner
    {
        get
        {
            var app = Application.Current;
            if (app is null)
            {
                return null;
            }

            var active = app.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible);
            return active ?? (app.MainWindow is { IsVisible: true } main ? main : null);
        }
    }

    private static bool? ShowCommon(CommonDialog dialog) => Owner is { } owner ? dialog.ShowDialog(owner) : dialog.ShowDialog();

    private static bool? ShowModal(Window dialog)
    {
        var owner = Owner;
        if (owner is not null && !ReferenceEquals(owner, dialog))
        {
            dialog.Owner = owner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            dialog.ShowInTaskbar = true;
            dialog.Topmost = true;
        }

        AppServices.Theme.Attach(dialog);
        return dialog.ShowDialog();
    }

    public IReadOnlyList<string> PickFiles(string title, string filter = "All files (*.*)|*.*", bool multiple = true)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter, Multiselect = multiple, CheckFileExists = true };
        return ShowCommon(dialog) == true ? dialog.FileNames : Array.Empty<string>();
    }

    public string? PickArchive(string title = "Open archive")
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = ArchiveFormatInfo.OpenDialogFilter,
            Multiselect = false,
            CheckFileExists = true,
        };
        return ShowCommon(dialog) == true ? dialog.FileName : null;
    }

    public string? PickFolder(string title, string? initialFolder = null)
    {
        var dialog = new OpenFolderDialog { Title = title, Multiselect = false };
        if (!string.IsNullOrWhiteSpace(initialFolder) && Directory.Exists(initialFolder))
        {
            dialog.InitialDirectory = initialFolder;
        }

        return ShowCommon(dialog) == true ? dialog.FolderName : null;
    }

    public IReadOnlyList<string> PickFolders(string title)
    {
        var dialog = new OpenFolderDialog { Title = title, Multiselect = true };
        return ShowCommon(dialog) == true ? dialog.FolderNames : Array.Empty<string>();
    }

    public string? PickSaveArchive(string suggestedPath)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Choose archive location",
            Filter = "ZIP archive (*.zip)|*.zip|TAR.GZ archive (*.tar.gz)|*.tar.gz|TAR archive (*.tar)|*.tar",
            FileName = Path.GetFileName(suggestedPath),
            InitialDirectory = Path.GetDirectoryName(suggestedPath) ?? string.Empty,
            OverwritePrompt = false,
            AddExtension = true,
        };
        return ShowCommon(dialog) == true ? dialog.FileName : null;
    }

    public void ShowMessage(string heading, string message, MessageKind kind = MessageKind.Info, string? details = null)
    {
        var dialog = new MessageDialog(heading, message, kind, new[] { new DialogButton("OK", "ok", IsAccent: true, IsDefault: true, IsCancel: true) }, details);
        ShowModal(dialog);
    }

    public bool Confirm(string heading, string message, string confirmText = "OK", bool destructive = false)
    {
        var dialog = new MessageDialog(heading, message, destructive ? MessageKind.Warning : MessageKind.Question, new[]
        {
            new DialogButton("Cancel", "cancel", IsCancel: true),
            new DialogButton(confirmText, "ok", IsAccent: true, IsDefault: true),
        });
        ShowModal(dialog);
        return dialog.Result == "ok";
    }

    public string? Choose(string heading, string message, MessageKind kind, params DialogButton[] buttons)
    {
        var dialog = new MessageDialog(heading, message, kind, buttons);
        ShowModal(dialog);
        return dialog.Result;
    }

    public string? AskPassword(string archivePath, bool previousAttemptFailed)
    {
        var dialog = new PasswordDialog(Path.GetFileName(archivePath), previousAttemptFailed);
        return ShowModal(dialog) == true ? dialog.Password : null;
    }

    public string? AskText(string title, string prompt, string initialValue, string okText, Func<string, string?>? validate = null)
    {
        var dialog = new InputDialog(title, prompt, initialValue, okText, validate);
        return ShowModal(dialog) == true ? dialog.Value : null;
    }

    public ConflictResolution AskConflict(FileConflict conflict)
    {
        var dialog = new ConflictDialog(conflict);
        ShowModal(dialog);
        return new ConflictResolution(dialog.Decision, dialog.ApplyToAllChecked);
    }

    public void ShowError(Exception ex, string heading = "Something went wrong")
    {
        var (title, kind) = ex switch
        {
            InsufficientStorageException => ("Not enough disk space", MessageKind.Error),
            CorruptArchiveException => ("The archive could not be read", MessageKind.Error),
            UnsupportedArchiveException => ("Not supported", MessageKind.Warning),
            WrongPasswordException => ("Incorrect password", MessageKind.Error),
            PasswordRequiredException => ("Password required", MessageKind.Warning),
            ArchiveReadOnlyException => ("This archive cannot be changed", MessageKind.Warning),
            ZipMasterException => (heading, MessageKind.Warning),
            _ => (heading, MessageKind.Error),
        };

        var message = ex is ZipMasterException ? ex.Message : $"{ex.Message}";
        ShowMessage(title, message, kind);
    }
}

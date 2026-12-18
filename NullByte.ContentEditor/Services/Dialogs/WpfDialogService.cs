using Microsoft.Win32;
using System.Windows;

namespace NullByte.ContentEditor.Services.Dialogs;

/// <summary>WPF implementation of the editor dialog boundary.</summary>
public sealed class WpfDialogService : IDialogService
{
    public Task<string?> SelectManifestAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open Content Package",
            Filter = "Content package manifest (manifest.json)|manifest.json|JSON files (*.json)|*.json",
            FileName = "manifest.json",
            CheckFileExists = true,
            CheckPathExists = true,
            Multiselect = false
        };

        return Task.FromResult(dialog.ShowDialog() == true ? dialog.FileName : null);
    }

    public Task<bool> ConfirmDiscardChangesAsync()
    {
        var result = MessageBox.Show(
            "The current content package has unsaved draft changes. Opening another package will discard them.\n\nDiscard Changes and Open?",
            "Discard draft changes",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        return Task.FromResult(result == MessageBoxResult.Yes);
    }

    public Task ShowMessageAsync(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        return Task.CompletedTask;
    }

    public Task<bool> ConfirmAsync(string title, string message) =>
        Task.FromResult(MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes);
}

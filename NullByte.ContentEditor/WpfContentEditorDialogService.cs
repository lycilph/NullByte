using Microsoft.Win32;
using System.IO;
using System.Windows;

namespace NullByte.ContentEditor;

internal sealed class WpfContentEditorDialogService : IContentEditorDialogService
{
    public string? SelectContentProjectDirectory()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "NullByte content project (content.json)|content.json",
            Title = "Open NullByte Content Project",
            CheckFileExists = true
        };

        return dialog.ShowDialog() == true
            ? Path.GetDirectoryName(dialog.FileName)
            : null;
    }

    public void ShowError(string title, string message)
    {
        MessageBox.Show(title + Environment.NewLine + Environment.NewLine + message,
            title, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}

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

    public string? SelectSaveGameFile()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "NullByte save games (*.json)|*.json|All files (*.*)|*.*",
            Title = "Open NullByte Save Game",
            CheckFileExists = true
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? SelectSaveGameSavePath(string? currentPath)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "NullByte save games (*.json)|*.json",
            Title = "Save NullByte Game",
            FileName = string.IsNullOrWhiteSpace(currentPath) ? "save.json" : Path.GetFileName(currentPath),
            InitialDirectory = string.IsNullOrWhiteSpace(currentPath) ? null : Path.GetDirectoryName(currentPath),
            DefaultExt = ".json",
            AddExtension = true
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public void ShowError(string title, string message)
    {
        MessageBox.Show(title + Environment.NewLine + Environment.NewLine + message,
            title, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}

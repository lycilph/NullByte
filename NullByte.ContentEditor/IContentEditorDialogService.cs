namespace NullByte.ContentEditor;

public interface IContentEditorDialogService
{
    string? SelectContentProjectDirectory();
    string? SelectSaveGameFile();
    string? SelectSaveGameSavePath(string? currentPath);
    void ShowError(string title, string message);
}

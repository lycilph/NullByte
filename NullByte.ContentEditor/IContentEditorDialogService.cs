namespace NullByte.ContentEditor;

public interface IContentEditorDialogService
{
    string? SelectContentProjectDirectory();

    void ShowError(string title, string message);
}

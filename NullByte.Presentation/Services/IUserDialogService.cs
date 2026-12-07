namespace NullByte.Services;

/// <summary>
/// Provides confirmation and error dialogs to presentation view models.
/// </summary>
public interface IUserDialogService
{
    bool Confirm(string title, string message);

    void ShowError(string title, string message);
}

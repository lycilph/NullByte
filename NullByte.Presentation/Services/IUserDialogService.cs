namespace NullByte.Services;

/// <summary>
/// Provides confirmation, information and error dialogs to presentation view models.
/// </summary>
public interface IUserDialogService
{
    bool Confirm(string title, string message);

    /// <summary>
    /// Shows an informational message in the window associated with the supplied view-model context.
    /// The context must be registered with MahApps DialogParticipation.
    /// </summary>
    Task ShowInformationAsync(object context, string title, string message);

    void ShowError(string title, string message);
}

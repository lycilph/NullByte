namespace NullByte.Services;

/// <summary>
/// Provides confirmation, information and error dialogs to presentation view models.
/// </summary>
public interface IUserDialogService
{
    /// <summary>
    /// Shows a confirmation dialog in the window associated with the supplied view-model context.
    /// </summary>
    Task<bool> ConfirmAsync(object context, string title, string message);

    /// <summary>
    /// Shows an informational message in the window associated with the supplied view-model context.
    /// </summary>
    Task ShowInformationAsync(object context, string title, string message);

    /// <summary>
    /// Shows an error message in the window associated with the supplied view-model context.
    /// </summary>
    Task ShowErrorAsync(object context, string title, string message);
}

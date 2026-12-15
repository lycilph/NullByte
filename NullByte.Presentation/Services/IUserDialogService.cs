using NullByte.Core.Persistence.Contracts;

namespace NullByte.Presentation.Services;

/// <summary>
/// Provides confirmation, information and error dialogs to presentation view models.
/// </summary>
public interface IUserDialogService
{
    /// <summary>
    /// Shows a confirmation dialog in the application shell.
    /// </summary>
    Task<bool> ConfirmAsync(string title, string message);

    /// <summary>Shows the new-game mode selection dialog. Null indicates cancellation.</summary>
    Task<ProgressionMode?> SelectNewGameModeAsync(string title, string message);

    /// <summary>
    /// Shows an informational message in the application shell.
    /// </summary>
    Task ShowInformationAsync(string title, string message);

    /// <summary>
    /// Shows an error message in the application shell.
    /// </summary>
    Task ShowErrorAsync(string title, string message);
}

using NullByte.Core.Gameplay;

namespace NullByte.Presentation.Shared.Dialogs;

public static class DialogServiceExtensions
{
    public static Task ShowInformationAsync(
        this IDialogService dialogs,
        string title,
        string message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        return dialogs.ShowAsync(
            new MessageDialogViewModel(title, message, DialogMessageKind.Information),
            cancellationToken);
    }

    public static Task ShowErrorAsync(
        this IDialogService dialogs,
        string title,
        string message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        return dialogs.ShowAsync(
            new MessageDialogViewModel(title, message, DialogMessageKind.Error),
            cancellationToken);
    }

    public static Task<bool> ConfirmAsync(
        this IDialogService dialogs,
        string title,
        string message,
        string confirmLabel,
        string cancelLabel,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        return dialogs.ShowAsync(
            new MessageDialogViewModel(
                title,
                message,
                DialogMessageKind.Confirmation,
                confirmLabel,
                cancelLabel),
            cancellationToken);
    }

    public static Task<GameMode?> SelectNewGameModeAsync(
        this IDialogService dialogs,
        string title,
        string message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        return dialogs.ShowAsync(
            new NewGameDialogViewModel(title, message),
            cancellationToken);
    }
}

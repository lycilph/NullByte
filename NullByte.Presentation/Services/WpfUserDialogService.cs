using MahApps.Metro.Controls.Dialogs;
using NullByte.ViewModels.Shell;

namespace NullByte.Services;

public sealed class WpfUserDialogService(
    IDialogCoordinator dialogCoordinator,
    ShellViewModel shellViewModel) : IUserDialogService
{
    public async Task<bool> ConfirmAsync(string title, string message)
    {
        var settings = new MetroDialogSettings
        {
            AffirmativeButtonText = "YES",
            NegativeButtonText = "NO",
            ColorScheme = MetroDialogColorScheme.Theme,
            AnimateShow = true,
            AnimateHide = true,
            DialogTitleFontSize = 16,
            DialogMessageFontSize = 14,
            DialogButtonFontSize = 12,
            DefaultButtonFocus = MessageDialogResult.Negative,
            DialogResultOnCancel = MessageDialogResult.Negative
        };

        var result = await dialogCoordinator.ShowMessageAsync(
            shellViewModel,
            title,
            message,
            MessageDialogStyle.AffirmativeAndNegative,
            settings);

        return result == MessageDialogResult.Affirmative;
    }

    public Task ShowInformationAsync(string title, string message) =>
        dialogCoordinator.ShowMessageAsync(shellViewModel, title, message, MessageDialogStyle.Affirmative);

    public async Task ShowErrorAsync(string title, string message)
    {
        await dialogCoordinator.ShowMessageAsync(shellViewModel, title, message, MessageDialogStyle.Affirmative);
    }
}

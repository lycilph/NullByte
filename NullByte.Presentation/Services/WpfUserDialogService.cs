using MahApps.Metro.Controls.Dialogs;

namespace NullByte.Services;

public sealed class WpfUserDialogService(IDialogCoordinator dialogCoordinator) : IUserDialogService
{
    public async Task<bool> ConfirmAsync(object context, string title, string message)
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
            context,
            title,
            message,
            MessageDialogStyle.AffirmativeAndNegative,
            settings);

        return result == MessageDialogResult.Affirmative;
    }

    public Task ShowInformationAsync(object context, string title, string message) =>
        dialogCoordinator.ShowMessageAsync(context, title, message, MessageDialogStyle.Affirmative);

    public async Task ShowErrorAsync(object context, string title, string message)
    {
        await dialogCoordinator.ShowMessageAsync(context, title, message, MessageDialogStyle.Affirmative);
    }
}

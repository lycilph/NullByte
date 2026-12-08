using System.Windows;
using System.Windows.Media;
using MahApps.Metro.Controls.Dialogs;
using NullByte.ViewModels.Shell;
using NullByte.Views.Dialogs;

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

    public async Task ShowInformationAsync(string title, string message)
    {
        var view = new SystemMessageDialogView(title, message);
        var dialog = new CustomDialog
        {
            Content = view,
            Background = Brushes.Transparent,
            DialogContentWidth = new GridLength(520),
            DialogContentMargin = new GridLength(1, GridUnitType.Star)
        };
        var settings = new MetroDialogSettings
        {
            ColorScheme = MetroDialogColorScheme.Theme,
            AnimateShow = true,
            AnimateHide = true,
            DialogTitleFontSize = 16,
            DialogMessageFontSize = 14,
            DialogButtonFontSize = 12
        };
        var acknowledged = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnAcknowledgeRequested(object? sender, EventArgs args) =>
            acknowledged.TrySetResult(true);

        view.AcknowledgeRequested += OnAcknowledgeRequested;
        await dialogCoordinator.ShowMetroDialogAsync(shellViewModel, dialog, settings);

        try
        {
            await acknowledged.Task;
        }
        finally
        {
            view.AcknowledgeRequested -= OnAcknowledgeRequested;
            await dialogCoordinator.HideMetroDialogAsync(shellViewModel, dialog, settings);
        }
    }

    public async Task ShowErrorAsync(string title, string message)
    {
        await dialogCoordinator.ShowMessageAsync(shellViewModel, title, message, MessageDialogStyle.Affirmative);
    }
}

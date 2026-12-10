using System.Windows;
using System.Windows.Media;
using MahApps.Metro.Controls.Dialogs;
using NullByte.ViewModels.Shell;
using NullByte.Views.Dialogs;

namespace NullByte.Presentation.Services;

public sealed class WpfUserDialogService(
    IDialogCoordinator dialogCoordinator,
    Func<ShellViewModel> shellViewModelFactory) : IUserDialogService
{
    public Task<bool> ConfirmAsync(string title, string message) =>
        ShowCustomDialogAsync(title, message, SystemMessageDialogKind.Confirmation);

    public async Task ShowInformationAsync(string title, string message)
    {
        await ShowCustomDialogAsync(title, message, SystemMessageDialogKind.Information);
    }

    public async Task ShowErrorAsync(string title, string message)
    {
        await ShowCustomDialogAsync(title, message, SystemMessageDialogKind.Error);
    }

    private async Task<bool> ShowCustomDialogAsync(
        string title,
        string message,
        SystemMessageDialogKind kind)
    {
        var shellViewModel = shellViewModelFactory();
        var view = new SystemMessageDialogView(title, message, kind);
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
        var completion = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        void OnCompleted(bool result) => completion.TrySetResult(result);

        view.Completed += OnCompleted;
        var shown = false;

        try
        {
            await dialogCoordinator.ShowMetroDialogAsync(shellViewModel, dialog, settings);
            shown = true;
            return await completion.Task;
        }
        finally
        {
            view.Completed -= OnCompleted;

            if (shown)
                await dialogCoordinator.HideMetroDialogAsync(shellViewModel, dialog, settings);
        }
    }
}

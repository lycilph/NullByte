using MahApps.Metro.Controls.Dialogs;
using NullByte.ViewModels.Shell;
using NullByte.ViewModels.Workspace;
using NullByte.Views.Dialogs;
using System.Windows;
using System.Windows.Media;

namespace NullByte.Presentation.Services;

/// <summary>
/// Hosts the single live-bound focused-activity dialog as a MahApps custom
/// dialog on the shell. Show and hide operations are serialized so a hide
/// requested while the dialog is still animating in is applied afterwards.
/// </summary>
public sealed class WpfActiveActivityDialogService(
    IDialogCoordinator dialogCoordinator,
    Func<ShellViewModel> shellViewModelFactory) : IActiveActivityDialogService
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private CustomDialog? dialog;
    private ShellViewModel? shellViewModel;
    private MetroDialogSettings? settings;
    private TaskCompletionSource<object?>? completion;

    public async Task ShowAsync(ActiveActivityViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        Task completionTask;

        await gate.WaitAsync();
        try
        {
            if (dialog is not null && completion is not null)
            {
                completionTask = completion.Task;
            }
            else
            {
                shellViewModel = shellViewModelFactory();
                var view = new ActiveActivityDialogView { DataContext = viewModel };
                settings = new MetroDialogSettings
                {
                    ColorScheme = MetroDialogColorScheme.Theme,
                    AnimateShow = true,
                    AnimateHide = true,
                    DialogTitleFontSize = 16,
                    DialogMessageFontSize = 14,
                    DialogButtonFontSize = 12
                };
                completion = new TaskCompletionSource<object?>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                // The view is a fixed-size rain backdrop around the panel; MahApps
                // centers it in the dimmed shell, clipping rain (never the panel)
                // on smaller windows.
                dialog = new CustomDialog
                {
                    Content = view,
                    Background = Brushes.Transparent,
                    DialogContentWidth = new GridLength(920),
                    DialogContentMargin = new GridLength(0)
                };
                completionTask = completion.Task;

                try
                {
                    await dialogCoordinator.ShowMetroDialogAsync(shellViewModel, dialog, settings);
                }
                catch
                {
                    dialog = null;
                    shellViewModel = null;
                    settings = null;
                    completion.TrySetResult(null);
                    completion = null;
                    throw;
                }
            }
        }
        finally
        {
            gate.Release();
        }

        await completionTask;
    }

    public async Task HideAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (dialog is null || shellViewModel is null || settings is null || completion is null)
                return;

            var shownDialog = dialog;
            var shownShellViewModel = shellViewModel;
            var shownSettings = settings;
            var shownCompletion = completion;
            dialog = null;
            shellViewModel = null;
            settings = null;
            completion = null;

            shownCompletion.TrySetResult(null);
            await dialogCoordinator.HideMetroDialogAsync(shownShellViewModel, shownDialog, shownSettings);
        }
        finally
        {
            gate.Release();
        }
    }
}

using MahApps.Metro.Controls.Dialogs;
using NullByte.ViewModels.Shell;
using NullByte.ViewModels.Workspace;
using NullByte.ViewModels.Workspace.Activities;
using NullByte.Views.Dialogs;
using System.Windows;
using System.Windows.Data;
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
    /// <summary>Distance from the window top to the MahApps dialog presenter's top edge.</summary>
    private const double OverlayTopInset = 10;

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
                // MahApps offers no dialog-content height, so size the view to
                // the shell content area (ShellWindow's ContentHost, below the
                // title bar) instead of the whole window: the rain backdrop
                // then covers the workspace area - but not the title bar - and
                // follows resizes.
                if (Application.Current?.MainWindow is { } mainWindow)
                {
                    var contentArea = mainWindow.FindName("ContentHost") as FrameworkElement;
                    var boundsSource = contentArea ?? (FrameworkElement)mainWindow;
                    view.SetBinding(FrameworkElement.WidthProperty,
                        new Binding(nameof(FrameworkElement.ActualWidth)) { Source = boundsSource });
                    view.SetBinding(FrameworkElement.HeightProperty,
                        new Binding(nameof(FrameworkElement.ActualHeight)) { Source = boundsSource });

                    if (contentArea is not null)
                    {
                        // The dialog presenter spans the title bar too; push the
                        // view down by the content area's offset in the window
                        // so its top aligns with the workspace, not the title bar.
                        // The presenter itself starts 10 DIP below the window
                        // top (MahApps overlay inset), which must not be counted
                        // twice or a strip of the content area stays uncovered.
                        var titleBarOffset = contentArea.TranslatePoint(new Point(0, 0), mainWindow).Y;
                        view.Margin = new Thickness(0, Math.Max(0, titleBarOffset - OverlayTopInset), 0, 0);
                    }
                }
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
                dialog = new CustomDialog
                {
                    Content = view,
                    Background = Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Top,
                    DialogContentWidth = new GridLength(1, GridUnitType.Star),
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

using MahApps.Metro.Controls.Dialogs;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NullByte.Presentation.ViewModels;

namespace NullByte.Presentation.Shared.Dialogs;

public sealed class MahAppsDialogService : IDialogService
{
    private readonly IDialogCoordinator coordinator;
    private readonly Func<MainWindowViewModel?> hostAccessor;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly object activeLock = new();
    private IDialogViewModel? activeDialog;

    public MahAppsDialogService(
        IDialogCoordinator coordinator,
        Func<MainWindowViewModel?> hostAccessor)
    {
        ArgumentNullException.ThrowIfNull(coordinator);
        ArgumentNullException.ThrowIfNull(hostAccessor);
        this.coordinator = coordinator;
        this.hostAccessor = hostAccessor;
    }

    public async Task<TResult> ShowAsync<TResult>(
        DialogViewModel<TResult> dialog,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        if (cancellationToken.IsCancellationRequested)
            return default!;

        try
        {
            await gate.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return default!;
        }

        try
        {
            if (cancellationToken.IsCancellationRequested)
                return default!;

            var host = hostAccessor()
                ?? throw new InvalidOperationException("No dialog host is available.");
            var previousFocus = Keyboard.FocusedElement;
            var customDialog = new CustomDialog
            {
                Content = new ContentControl
                {
                    Content = dialog,
                    Focusable = false,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch
                },
                Background = Brushes.Transparent,
                DialogContentWidth = new GridLength(dialog.Width),
                DialogContentMargin = new GridLength(1, GridUnitType.Star)
            };
            var settings = CreateSettings();
            var shown = false;
            using var cancellation = cancellationToken.Register(dialog.Cancel);
            lock (activeLock)
                activeDialog = dialog;

            try
            {
                await coordinator.ShowMetroDialogAsync(host, customDialog, settings);
                shown = true;
                return await dialog.Completion;
            }
            finally
            {
                lock (activeLock)
                {
                    if (ReferenceEquals(activeDialog, dialog))
                        activeDialog = null;
                }

                if (shown)
                    await coordinator.HideMetroDialogAsync(host, customDialog, settings);
                RestoreFocus(previousFocus);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    public void CancelActive()
    {
        IDialogViewModel? dialog;
        lock (activeLock)
            dialog = activeDialog;
        dialog?.Cancel();
    }

    private static MetroDialogSettings CreateSettings() => new()
    {
        ColorScheme = MetroDialogColorScheme.Theme,
        AnimateShow = true,
        AnimateHide = true,
        DialogTitleFontSize = 16,
        DialogMessageFontSize = 14,
        DialogButtonFontSize = 12
    };

    private static void RestoreFocus(IInputElement? previousFocus)
    {
        if (previousFocus is UIElement { IsVisible: true } element &&
            PresentationSource.FromVisual(element) is not null)
        {
            Keyboard.Focus(element);
        }
    }
}

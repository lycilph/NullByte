using MahApps.Metro.Controls.Dialogs;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace NullByte.Presentation.Shared.Dialogs;

public sealed class MahAppsDialogService : IDialogService
{
    private readonly IDialogCoordinator coordinator;
    private readonly Func<object?> hostAccessor;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly object activeLock = new();
    private readonly Dictionary<Type, Func<object>> viewFactories = [];
    private readonly object viewFactoryLock = new();
    private IDialogViewModel? activeDialog;

    public MahAppsDialogService(
        IDialogCoordinator coordinator,
        Func<object?> hostAccessor)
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
            Func<object>? viewFactory;
            lock (viewFactoryLock)
                viewFactories.TryGetValue(dialog.GetType(), out viewFactory);
            var content = new ContentControl
            {
                Focusable = false,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            if (viewFactory is null)
            {
                content.Content = dialog;
            }
            else
            {
                var view = viewFactory();
                content.Content = view ?? dialog;
                if (view is not null)
                    content.DataContext = dialog;
            }

            var customDialog = new CustomDialog
            {
                Content = content,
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

    public IDisposable RegisterView(Type viewModelType, Func<object> viewFactory)
    {
        ArgumentNullException.ThrowIfNull(viewModelType);
        ArgumentNullException.ThrowIfNull(viewFactory);

        lock (viewFactoryLock)
            viewFactories[viewModelType] = viewFactory;
        return new ViewRegistration(this, viewModelType, viewFactory);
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

    private sealed class ViewRegistration : IDisposable
    {
        private readonly MahAppsDialogService owner;
        private readonly Type viewModelType;
        private readonly Func<object> viewFactory;
        private int disposed;

        public ViewRegistration(MahAppsDialogService owner, Type viewModelType, Func<object> viewFactory)
        {
            this.owner = owner;
            this.viewModelType = viewModelType;
            this.viewFactory = viewFactory;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            lock (owner.viewFactoryLock)
            {
                if (owner.viewFactories.TryGetValue(viewModelType, out var current) &&
                    ReferenceEquals(current, viewFactory))
                {
                    owner.viewFactories.Remove(viewModelType);
                }
            }
        }
    }
}

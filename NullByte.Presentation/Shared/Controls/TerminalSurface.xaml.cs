using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.ViewModels;

namespace NullByte.Presentation.Shared.Controls;

public partial class TerminalSurface : UserControl
{
    public static readonly DependencyProperty TerminalProperty = DependencyProperty.Register(
        nameof(Terminal),
        typeof(TerminalViewModel),
        typeof(TerminalSurface),
        new PropertyMetadata(null, OnTerminalChanged));

    public static readonly DependencyProperty ActivityProperty = DependencyProperty.Register(
        nameof(Activity),
        typeof(ActivityPresenter),
        typeof(TerminalSurface),
        new PropertyMetadata(null, OnActivityChanged));

    public static readonly DependencyProperty OperationProperty = DependencyProperty.Register(
        nameof(Operation),
        typeof(TerminalOperationViewModel),
        typeof(TerminalSurface),
        new PropertyMetadata(null));

    private TerminalViewModel? terminal;
    private ActivityPresenter? activity;
    private Window? hookedWindow;

    public TerminalSurface()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += OnIsVisibleChanged;
    }

    public TerminalViewModel? Terminal
    {
        get => (TerminalViewModel?)GetValue(TerminalProperty);
        set => SetValue(TerminalProperty, value);
    }

    public ActivityPresenter? Activity
    {
        get => (ActivityPresenter?)GetValue(ActivityProperty);
        set => SetValue(ActivityProperty, value);
    }

    public TerminalOperationViewModel? Operation
    {
        get => (TerminalOperationViewModel?)GetValue(OperationProperty);
        set => SetValue(OperationProperty, value);
    }

    public void FocusActiveSurface()
    {
        if (activity?.IsBlocking == true)
            FocusFocusedPanel();
        else
            FocusInputAtEnd();
    }

    private static void OnTerminalChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var surface = (TerminalSurface)sender;
        surface.UnhookTerminal();
        surface.HookTerminal(e.NewValue as TerminalViewModel);
    }

    private static void OnActivityChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var surface = (TerminalSurface)sender;
        surface.UnhookActivity();
        surface.HookActivity(e.NewValue as ActivityPresenter);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        UpdateCompletionPopup();
        ScrollOutputToEnd();
        var window = Window.GetWindow(this);
        if (!ReferenceEquals(window, hookedWindow))
        {
            UnhookWindow();
            hookedWindow = window;
            if (hookedWindow is not null)
            {
                hookedWindow.Activated += OnWindowActivated;
                hookedWindow.PreviewKeyDown += OnWindowPreviewKeyDown;
                hookedWindow.PreviewMouseLeftButtonUp += OnWindowPreviewMouseLeftButtonUp;
            }
        }

        if (IsVisible && terminal is { IsBlocked: false } && activity?.IsBlocking != true)
            FocusActiveSurface();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (CompletionPopup is not null)
            CompletionPopup.IsOpen = false;
        UnhookWindow();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        UpdateCompletionPopup();
        if (e.NewValue is true)
            FocusActiveSurface();
    }

    private void OnWindowActivated(object? sender, EventArgs e)
    {
        if (IsVisible)
            FocusActiveSurface();
    }

    private void OnWindowPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!IsVisible || terminal is null || !terminal.IsInputEnabled || activity?.IsBlocking == true)
            return;
        if (e.OriginalSource is DependencyObject source && IsNonTerminalFocusTarget(source))
            return;
        FocusInputAtEnd();
    }

    private static bool IsNonTerminalFocusTarget(DependencyObject source)
    {
        for (var current = source; current is not null; current = GetParent(current))
        {
            if (current is TextBoxBase or PasswordBox or ComboBox or DebugPanel)
                return true;
        }
        return false;
    }

    private static DependencyObject? GetParent(DependencyObject child) =>
        child is FrameworkContentElement content
            ? content.Parent
            : child is Visual or Visual3D
                ? VisualTreeHelper.GetParent(child)
                : LogicalTreeHelper.GetParent(child);

    // Handled on the window because the input box is disabled while an operation runs.
    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.C || Keyboard.Modifiers != ModifierKeys.Control)
            return;
        if (!IsVisible || Operation is not { IsActive: true } operation)
            return;
        // Leave Ctrl+C as copy when text is selected, e.g. in the debug panel.
        if (Keyboard.FocusedElement is TextBox { SelectionLength: > 0 })
            return;

        e.Handled = true;
        operation.CancelCommand.Execute(null);
    }

    private void UnhookWindow()
    {
        if (hookedWindow is null)
            return;
        hookedWindow.Activated -= OnWindowActivated;
        hookedWindow.PreviewKeyDown -= OnWindowPreviewKeyDown;
        hookedWindow.PreviewMouseLeftButtonUp -= OnWindowPreviewMouseLeftButtonUp;
        hookedWindow = null;
    }

    private void HookTerminal(TerminalViewModel? newTerminal)
    {
        if (newTerminal is null)
            return;

        terminal = newTerminal;
        terminal.Lines.CollectionChanged += OnLinesChanged;
        terminal.PropertyChanged += OnTerminalPropertyChanged;
        UpdateCompletionPopup();
    }

    private void UnhookTerminal()
    {
        if (terminal is null)
            return;

        terminal.Lines.CollectionChanged -= OnLinesChanged;
        terminal.PropertyChanged -= OnTerminalPropertyChanged;
        terminal = null;
        UpdateCompletionPopup();
    }

    private void HookActivity(ActivityPresenter? newActivity)
    {
        if (newActivity is null)
            return;

        activity = newActivity;
        activity.PropertyChanged += OnActivityPropertyChanged;
    }

    private void UnhookActivity()
    {
        if (activity is null)
            return;

        activity.PropertyChanged -= OnActivityPropertyChanged;
        activity = null;
    }

    private void OnActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ActivityPresenter.IsBlocking))
            FocusActiveSurface();
    }

    private void OnTerminalPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TerminalViewModel.IsCompletionOpen))
        {
            UpdateCompletionPopup();
            if (terminal?.IsCompletionOpen == true && terminal.HighlightedCandidate is { } candidate)
                ScrollCandidateIntoView(candidate);
            return;
        }

        if (e.PropertyName == nameof(TerminalViewModel.HighlightedCandidate))
        {
            if (terminal?.IsCompletionOpen == true && terminal.HighlightedCandidate is { } candidate)
                ScrollCandidateIntoView(candidate);
            return;
        }

        if (e.PropertyName != nameof(TerminalViewModel.IsInputEnabled) || terminal?.IsInputEnabled != true)
            return;

        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (InputBox.IsEnabled && InputBox.IsVisible && Window.GetWindow(this)?.IsActive == true)
                InputBox.Focus();
        }));
    }

    private void UpdateCompletionPopup()
    {
        if (CompletionPopup is null)
            return;
        var shouldOpen = IsLoaded && IsVisible && terminal?.IsCompletionOpen == true;
        if (CompletionPopup.IsOpen != shouldOpen)
            CompletionPopup.IsOpen = shouldOpen;
    }

    private void ScrollCandidateIntoView(string candidate)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (terminal?.IsCompletionOpen == true)
                CompletionList.ScrollIntoView(candidate);
        }));
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
            ScrollOutputToEnd();
    }

    private void ScrollOutputToEnd()
    {
        if (!IsLoaded)
            return;
        OutputScroll.ScrollToEnd();
    }

    private async void OnInputPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (terminal is null || terminal.IsBlocked)
            return;

        if (e.Key == Key.Tab)
        {
            e.Handled = true;
            if (terminal.IsCompletionOpen)
            {
                terminal.MoveCompletionHighlight(1);
                return;
            }

            if (InputBox.CaretIndex != InputBox.Text.Length)
            {
                InputBox.CaretIndex = InputBox.Text.Length;
                return;
            }

            var handled = await terminal.CompleteAsync();
            if (handled)
                FocusInputAtEnd();
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (terminal.IsCompletionOpen)
            {
                terminal.CloseCompletion();
                return;
            }

            terminal.ClearInput();
            FocusInputAtEnd();
            return;
        }

        if (!terminal.IsCompletionOpen)
        {
            if (e.Key == Key.Up)
            {
                terminal.MoveHistory(-1);
                e.Handled = true;
                FocusInputAtEnd();
            }
            else if (e.Key == Key.Down)
            {
                terminal.MoveHistory(1);
                e.Handled = true;
                FocusInputAtEnd();
            }

            return;
        }

        switch (e.Key)
        {
            case Key.Up:
                terminal.MoveCompletionHighlight(-1);
                e.Handled = true;
                break;
            case Key.Down:
                terminal.MoveCompletionHighlight(1);
                e.Handled = true;
                break;
            case Key.Enter:
                terminal.AcceptHighlightedCompletion();
                e.Handled = true;
                FocusInputAtEnd();
                break;
            case Key.Back:
            case Key.Delete:
            case Key.Space:
                terminal.CloseCompletion();
                break;
        }
    }

    private void OnInputPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (terminal is null || terminal.IsBlocked)
            return;
        if (terminal.IsCompletionOpen)
            terminal.CloseCompletion();
    }

    private void OnInputSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (terminal is null || terminal.IsBlocked)
            return;
        terminal.InvalidatePendingCompletion();
    }

    private void OnCompletionListMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (terminal is null || terminal.IsBlocked || e.OriginalSource is not DependencyObject source)
            return;

        if (ItemsControl.ContainerFromElement(CompletionList, source) is not ListBoxItem item)
            return;

        if ((item.Content as string ?? item.DataContext as string) is not { } candidate)
            return;

        terminal.AcceptCompletion(candidate);
        e.Handled = true;
        FocusInputAtEnd();
    }

    private void FocusInputAtEnd()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!InputBox.IsEnabled || !InputBox.IsVisible)
                return;

            InputBox.Focus();
            Keyboard.Focus(InputBox);
            InputBox.CaretIndex = InputBox.Text.Length;
            InputBox.SelectionLength = 0;
        }));
    }

    private void FocusFocusedPanel()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!FocusedActivityPanel.IsVisible)
                return;

            if (BackgroundButton.IsEnabled && BackgroundButton.IsVisible)
            {
                BackgroundButton.Focus();
                Keyboard.Focus(BackgroundButton);
            }
            else if (StopButton.IsEnabled && StopButton.IsVisible)
            {
                StopButton.Focus();
                Keyboard.Focus(StopButton);
            }
        }));
    }
}

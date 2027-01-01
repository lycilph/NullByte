using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using NullByte.Presentation.ContentEditor.Framework;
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

    public static readonly DependencyProperty OverlayProperty = DependencyProperty.Register(
        nameof(Overlay),
        typeof(object),
        typeof(TerminalSurface),
        new PropertyMetadata(null));

    private TerminalViewModel? terminal;
    private TerminalViewModel? subscribedTerminal;
    private ActivityPresenter? activity;
    private ActivityPresenter? subscribedActivity;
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

    public object? Overlay
    {
        get => GetValue(OverlayProperty);
        set => SetValue(OverlayProperty, value);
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
        surface.UnsubscribeTerminal();
        surface.terminal = e.NewValue as TerminalViewModel;
        surface.SubscribeTerminal();
        surface.UpdateCompletionPopup();
    }

    private static void OnActivityChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var surface = (TerminalSurface)sender;
        surface.UnsubscribeActivity();
        surface.activity = e.NewValue as ActivityPresenter;
        surface.SubscribeActivity();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SubscribeTerminal();
        SubscribeActivity();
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
        UnsubscribeTerminal();
        UnsubscribeActivity();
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
        if (IsVisible && !IsContentEditorOpen())
            FocusActiveSurface();
    }

    private void OnWindowPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!IsVisible || terminal is null || !terminal.IsInputEnabled || activity?.IsBlocking == true)
            return;
        if (IsContentEditorOpen())
            return;
        if (e.OriginalSource is DependencyObject source && IsNonTerminalFocusTarget(source))
            return;
        FocusInputAtEnd();
    }

    private static bool IsNonTerminalFocusTarget(DependencyObject source)
    {
        for (var current = source; current is not null; current = GetParent(current))
        {
            if (current is TextBoxBase or PasswordBox or ComboBox or DebugPanel or ContentEditorOverlay)
                return true;
            if (current is ICSharpCode.AvalonEdit.TextEditor or ICSharpCode.AvalonEdit.Editing.TextArea)
                return true;
        }
        return false;
    }

    private bool IsContentEditorOpen()
    {
        if (hookedWindow is null)
            return false;
        return FindContentEditorOverlay(hookedWindow) is { DataContext: ContentEditorHostViewModel { IsOpen: true } };
    }

    private static ContentEditorOverlay? FindContentEditorOverlay(DependencyObject root)
    {
        if (root is ContentEditorOverlay overlay)
            return overlay;
        if (root is not (Visual or Visual3D))
            return null;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            if (FindContentEditorOverlay(VisualTreeHelper.GetChild(root, index)) is { } found)
                return found;
        }
        return null;
    }

    private static DependencyObject? GetParent(DependencyObject child) =>
        child is FrameworkContentElement content
            ? content.Parent
            : child is Visual or Visual3D
                ? VisualTreeHelper.GetParent(child)
                : LogicalTreeHelper.GetParent(child);

    private void UnhookWindow()
    {
        if (hookedWindow is null)
            return;
        hookedWindow.Activated -= OnWindowActivated;
        hookedWindow.PreviewMouseLeftButtonUp -= OnWindowPreviewMouseLeftButtonUp;
        hookedWindow = null;
    }

    private void SubscribeTerminal()
    {
        if (!IsLoaded || subscribedTerminal is not null || terminal is null)
            return;

        subscribedTerminal = terminal;
        subscribedTerminal.Lines.CollectionChanged += OnLinesChanged;
        subscribedTerminal.PropertyChanged += OnTerminalPropertyChanged;
    }

    private void UnsubscribeTerminal()
    {
        if (subscribedTerminal is null)
            return;

        subscribedTerminal.Lines.CollectionChanged -= OnLinesChanged;
        subscribedTerminal.PropertyChanged -= OnTerminalPropertyChanged;
        subscribedTerminal = null;
    }

    private void SubscribeActivity()
    {
        if (!IsLoaded || subscribedActivity is not null || activity is null)
            return;

        subscribedActivity = activity;
        subscribedActivity.PropertyChanged += OnActivityPropertyChanged;
    }

    private void UnsubscribeActivity()
    {
        if (subscribedActivity is null)
            return;

        subscribedActivity.PropertyChanged -= OnActivityPropertyChanged;
        subscribedActivity = null;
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
            if (InputBox.IsEnabled && InputBox.IsVisible && Window.GetWindow(this)?.IsActive == true &&
                !IsContentEditorOpen())
            {
                InputBox.Focus();
            }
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
        if (IsContentEditorOpen())
            return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!InputBox.IsEnabled || !InputBox.IsVisible || IsContentEditorOpen())
                return;

            InputBox.Focus();
            Keyboard.Focus(InputBox);
            InputBox.CaretIndex = InputBox.Text.Length;
            InputBox.SelectionLength = 0;
        }));
    }

    private void FocusFocusedPanel()
    {
        if (IsContentEditorOpen())
            return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!FocusedActivityPanel.IsVisible || IsContentEditorOpen())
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

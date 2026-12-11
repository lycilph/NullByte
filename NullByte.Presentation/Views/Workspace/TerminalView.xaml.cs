using NullByte.ViewModels.Workspace;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace NullByte.Views.Workspace;

public partial class TerminalView : UserControl
{
    public TerminalView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        DataContextChanged += OnDataContextChanged;
        CommandInput.PreviewKeyDown += OnCommandInputPreviewKeyDown;
        CompletionList.PreviewKeyDown += OnCompletionListPreviewKeyDown;
    }

    private TerminalViewModel? observedViewModel;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Keyboard.Focus(CommandInput);
        ScrollOutputToEnd();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (observedViewModel is not null)
            observedViewModel.OutputLines.CollectionChanged -= OnOutputLinesCollectionChanged;

        observedViewModel = e.NewValue as TerminalViewModel;
        if (observedViewModel is not null)
        {
            observedViewModel.OutputLines.CollectionChanged += OnOutputLinesCollectionChanged;
            ScrollOutputToEnd();
        }
    }

    private void OnOutputLinesCollectionChanged(
        object? sender,
        System.Collections.Specialized.NotifyCollectionChangedEventArgs e) =>
        ScrollOutputToEnd();

    private void ScrollOutputToEnd()
    {
        Dispatcher.BeginInvoke(
            DispatcherPriority.ContextIdle,
            new Action(() =>
            {
                if (IsLoaded)
                    OutputScrollViewer.ScrollToEnd();
            }));
    }

    private void OnCompletionMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not TerminalViewModel viewModel)
            return;

        CommandInput.CaretIndex = viewModel.ApplySelectedCompletion();
        CommandInput.SelectionLength = 0;
        viewModel.DismissCompletions();
        FocusCommandInput();
    }

    private async void OnCommandInputPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not TerminalViewModel viewModel)
            return;

        if (e.Key is Key.Up or Key.Down)
        {
            if (viewModel.HasCompletionSuggestions)
                return;

            if (viewModel.NavigateCommandHistory(e.Key == Key.Up ? -1 : 1))
            {
                e.Handled = true;
                CommandInput.CaretIndex = CommandInput.Text.Length;
                CommandInput.SelectionLength = 0;
            }
            return;
        }

        if (e.Key != Key.Tab)
            return;

        e.Handled = true;
        CommandInput.CaretIndex = await viewModel.CompleteAtAsync(
            CommandInput.CaretIndex,
            Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        CommandInput.SelectionLength = 0;

        if (viewModel.HasCompletionSuggestions)
            FocusCompletionList();
    }

    private async void OnCompletionListPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not TerminalViewModel viewModel || !viewModel.HasCompletionSuggestions)
            return;

        if (e.Key is Key.Up or Key.Down)
        {
            e.Handled = true;
            viewModel.MoveCompletionSelection(e.Key == Key.Down ? 1 : -1);
            ScrollSelectedCompletionIntoView();
        }
        else if (e.Key == Key.Tab)
        {
            e.Handled = true;
            CommandInput.CaretIndex = await viewModel.CompleteAtAsync(
                CommandInput.CaretIndex,
                Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            CommandInput.SelectionLength = 0;
            ScrollSelectedCompletionIntoView();
            FocusCompletionList();
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            CommandInput.CaretIndex = viewModel.ApplySelectedCompletion();
            CommandInput.SelectionLength = 0;
            viewModel.DismissCompletions();
            FocusCommandInput();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            viewModel.DismissCompletions();
            FocusCommandInput();
        }
    }

    private void ScrollSelectedCompletionIntoView()
    {
        var selectedIndex = CompletionList.SelectedIndex;
        if (selectedIndex >= 0 && selectedIndex < CompletionList.Items.Count)
            CompletionList.ScrollIntoView(CompletionList.Items[selectedIndex]);
    }

    private void FocusCompletionList()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!CompletionList.IsVisible)
                return;

            CompletionList.Focus();
            Keyboard.Focus(CompletionList);
        }));
    }

    private void FocusCommandInput()
    {
        CommandInput.Focus();
        Keyboard.Focus(CommandInput);
    }
}

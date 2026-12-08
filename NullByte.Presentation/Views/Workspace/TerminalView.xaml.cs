using NullByte.ViewModels.Workspace;
using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.Views.Workspace;

public partial class TerminalView : UserControl
{
    public TerminalView()
    {
        InitializeComponent();
        Loaded += (_, _) => Keyboard.Focus(CommandInput);
        CommandInput.PreviewKeyDown += OnCommandInputPreviewKeyDown;
    }

    private void OnCompletionMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not TerminalViewModel viewModel)
            return;

        CommandInput.CaretIndex = viewModel.ApplySelectedCompletion();
        CommandInput.SelectionLength = 0;
        CommandInput.Focus();
    }

    private void OnCommandInputPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not TerminalViewModel viewModel)
            return;

        if (e.Key == Key.Tab)
        {
            e.Handled = true;
            CommandInput.CaretIndex = viewModel.CompleteAt(
                CommandInput.CaretIndex,
                Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            CommandInput.SelectionLength = 0;
        }
        else if (e.Key == Key.Escape && viewModel.HasCompletionSuggestions)
        {
            e.Handled = true;
            viewModel.DismissCompletions();
        }
        else if (viewModel.HasCompletionSuggestions && e.Key is Key.Up or Key.Down)
        {
            e.Handled = true;
            viewModel.MoveCompletionSelection(e.Key == Key.Down ? 1 : -1);
        }
        else if (viewModel.HasCompletionSuggestions && e.Key == Key.Enter)
        {
            e.Handled = true;
            CommandInput.CaretIndex = viewModel.ApplySelectedCompletion();
            CommandInput.SelectionLength = 0;
            viewModel.DismissCompletions();
        }
    }
}

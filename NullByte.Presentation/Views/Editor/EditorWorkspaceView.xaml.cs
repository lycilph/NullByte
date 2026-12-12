using NullByte.ViewModels.Editor;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace NullByte.Views.Editor;

public partial class EditorWorkspaceView : UserControl
{
    private EditorWorkspaceViewModel? observedViewModel;

    public EditorWorkspaceView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel();
        if (DataContext is EditorWorkspaceViewModel viewModel)
        {
            try
            {
                await viewModel.ActivateAsync();
            }
            catch (Exception exception)
            {
                Trace.TraceError("Editor activation failed: {0}", exception);
            }
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => DetachViewModel();

    private void AttachViewModel()
    {
        if (observedViewModel is not null || DataContext is not EditorWorkspaceViewModel viewModel)
            return;

        observedViewModel = viewModel;
        observedViewModel.OutputLines.CollectionChanged += OnOutputLinesChanged;
    }

    private void DetachViewModel()
    {
        if (observedViewModel is null)
            return;

        observedViewModel.OutputLines.CollectionChanged -= OnOutputLinesChanged;
        observedViewModel = null;
    }

    private void OnOutputLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && OutputList.Items.Count > 0)
            OutputList.ScrollIntoView(OutputList.Items[^1]);
    }

    private void OnPanelSplitterDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (DataContext is EditorWorkspaceViewModel viewModel)
            viewModel.AdjustBottomPanelHeight(e.VerticalChange);
    }

    private void OnProblemsMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is EditorWorkspaceViewModel viewModel
            && ProblemsList.SelectedItem is EditorDiagnosticViewModel diagnostic)
        {
            viewModel.OpenDiagnosticCommand.Execute(diagnostic);
        }
    }
}

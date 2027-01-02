using Nodify.Events;
using Nodify.Interactivity;
using NullByte.Presentation.ContentEditor.Graph;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace NullByte.Presentation.Shared.Controls;

public partial class ContentUnlockGraphView : UserControl
{
    private readonly GraphNodeDragController dragController = new();
    private UnlockGraphViewModel? subscribedViewModel;

    public ContentUnlockGraphView()
    {
        InitializeComponent();
        Editor.InputGestures = CreateReadOnlyGestures();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    public void FocusSearch()
    {
        GraphSearchBox.Focus();
        GraphSearchBox.SelectAll();
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => AttachViewModel(DataContext as UnlockGraphViewModel);

    private void OnUnloaded(object sender, RoutedEventArgs e) => AttachViewModel(null);

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
            AttachViewModel(e.NewValue as UnlockGraphViewModel);
    }

    private void AttachViewModel(UnlockGraphViewModel? viewModel)
    {
        if (ReferenceEquals(subscribedViewModel, viewModel))
            return;
        if (subscribedViewModel is not null)
            subscribedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        subscribedViewModel = viewModel;
        if (subscribedViewModel is not null)
            subscribedViewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            FocusSearch();
            e.Handled = true;
            return;
        }
        if (Keyboard.FocusedElement is TextBox)
            return;
        if (DataContext is not UnlockGraphViewModel viewModel)
            return;
        switch (e.Key)
        {
            case Key.OemQuestion:
                FocusSearch();
                e.Handled = true;
                break;
            case Key.Escape:
                viewModel.SelectNode(null);
                e.Handled = true;
                break;
            case Key.OemPlus:
            case Key.Add:
                viewModel.ZoomInCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.OemMinus:
            case Key.Subtract:
                viewModel.ZoomOutCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not UnlockGraphViewModel viewModel)
            return;
        if (e.Key == Key.Escape)
        {
            viewModel.SearchText = string.Empty;
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            viewModel.SelectFirstSearchMatch();
            e.Handled = true;
        }
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: TextBox box })
            return;
        box.Text = string.Empty;
        box.Focus();
        e.Handled = true;
    }

    private void OnConnectionMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: UnlockGraphEdgeViewModel edge } &&
            DataContext is UnlockGraphViewModel viewModel)
        {
            viewModel.SelectEdgeCommand.Execute(edge);
            e.Handled = true;
        }
    }

    private void OnNodePreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: UnlockGraphNodeViewModel node } element ||
            DataContext is not UnlockGraphViewModel viewModel)
        {
            return;
        }
        viewModel.SelectNode(node, navigateToTarget: false);
        if (e.ChangedButton != MouseButton.Left)
            return;
        dragController.Begin(
            Editor,
            element,
            node.X,
            node.Y,
            e,
            (x, y) => node.LocationPoint = new UnlockGraphPoint(x, y));
        e.Handled = true;
    }

    private void OnNodeMouseMove(object sender, MouseEventArgs e) => dragController.Move(e);

    private void OnNodePreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!dragController.IsDragging)
            return;
        var moved = dragController.HasMoved;
        dragController.End();
        e.Handled = true;
        if (!moved &&
            sender is FrameworkElement { DataContext: UnlockGraphNodeViewModel node } &&
            DataContext is UnlockGraphViewModel viewModel)
        {
            viewModel.SelectNode(node);
        }
    }

    private void OnNodeLostMouseCapture(object sender, MouseEventArgs e) => dragController.End();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DataContext is not UnlockGraphViewModel viewModel)
            return;
        switch (e.PropertyName)
        {
            case nameof(UnlockGraphViewModel.FitRequest):
                QueueCameraMove(() => Editor.FitToScreen());
                break;
            case nameof(UnlockGraphViewModel.CentreRequest):
                QueueCameraMove(() => Editor.BringIntoView(
                    new Point(viewModel.CentrePoint.X, viewModel.CentrePoint.Y),
                    animated: false));
                break;
            case nameof(UnlockGraphViewModel.ZoomInRequest):
                QueueCameraMove(() => Editor.ZoomIn());
                break;
            case nameof(UnlockGraphViewModel.ZoomOutRequest):
                QueueCameraMove(() => Editor.ZoomOut());
                break;
        }
    }

    private void OnMinimapZoom(object sender, ZoomEventArgs e) =>
        Editor.ZoomAtPosition(e.Zoom, e.Location);

    private void QueueCameraMove(Action move) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => ApplyCameraMove(move));

    private void ApplyCameraMove(Action move)
    {
        if (DataContext is not UnlockGraphViewModel viewModel)
            return;
        viewModel.BeginCameraMove();
        try
        {
            move();
        }
        finally
        {
            viewModel.EndCameraMove();
        }
    }

    private static EditorGestures CreateReadOnlyGestures()
    {
        var gestures = new EditorGestures();
        gestures.Editor.Selection.Unbind();
        gestures.Editor.SelectAll.Unbind();
        gestures.Editor.Cutting.Unbind();
        gestures.Editor.PushItems.Unbind();
        gestures.Editor.Keyboard.NavigateSelection.Unbind();
        gestures.Editor.Keyboard.ToggleSelected.Unbind();
        gestures.Editor.Keyboard.DragSelection.Unbind();
        gestures.Editor.Keyboard.DeselectAll.Unbind();
        gestures.Editor.Keyboard.Pan.Unbind();
        gestures.ItemContainer.Selection.Unbind();
        gestures.ItemContainer.Drag.Unbind();
        gestures.Connection.Disconnect.Unbind();
        gestures.Connection.Split.Unbind();
        gestures.Connection.Selection.Unbind();
        gestures.Connector.Connect.Unbind();
        gestures.Connector.Disconnect.Unbind();
        gestures.Editor.Pan.Value = new AnyGesture(
            new Nodify.Interactivity.MouseGesture(MouseAction.RightClick),
            new Nodify.Interactivity.MouseGesture(MouseAction.MiddleClick),
            new Nodify.Interactivity.MouseGesture(MouseAction.LeftClick, Key.Space));
        gestures.Editor.ZoomModifierKey = ModifierKeys.None;
        return gestures;
    }
}

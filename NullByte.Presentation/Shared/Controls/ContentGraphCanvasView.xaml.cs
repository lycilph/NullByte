using Nodify.Events;
using Nodify.Interactivity;
using NullByte.Presentation.ContentEditor.Graphs;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace NullByte.Presentation.Shared.Controls;

public partial class ContentGraphCanvasView : UserControl
{
    private readonly GraphNodeDragController dragController = new();
    private ContentGraphEditorViewModel? subscribedViewModel;

    public ContentGraphCanvasView()
    {
        InitializeComponent();
        Editor.InputGestures = CreateEditableGestures();
        Editor.AddHandler(
            UIElement.MouseLeftButtonUpEvent,
            new MouseButtonEventHandler(OnEditorMouseLeftButtonUp),
            handledEventsToo: true);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    public void FocusSearch()
    {
        GraphSearchBox.Focus();
        GraphSearchBox.SelectAll();
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => AttachViewModel(DataContext as ContentGraphEditorViewModel);

    private void OnUnloaded(object sender, RoutedEventArgs e) => AttachViewModel(null);

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
            AttachViewModel(e.NewValue as ContentGraphEditorViewModel);
    }

    private void AttachViewModel(ContentGraphEditorViewModel? viewModel)
    {
        if (ReferenceEquals(subscribedViewModel, viewModel))
            return;
        if (subscribedViewModel is not null)
            subscribedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        subscribedViewModel = viewModel;
        if (subscribedViewModel is not null)
            subscribedViewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DataContext is not ContentGraphEditorViewModel viewModel)
            return;
        switch (e.PropertyName)
        {
            case nameof(ContentGraphEditorViewModel.FitRequest):
                QueueCameraMove(() => Editor.FitToScreen());
                break;
            case nameof(ContentGraphEditorViewModel.CentreRequest):
                QueueCameraMove(() => Editor.BringIntoView(
                    new Point(viewModel.CentrePoint.X, viewModel.CentrePoint.Y),
                    animated: false));
                break;
            case nameof(ContentGraphEditorViewModel.ZoomInRequest):
                QueueCameraMove(() => Editor.ZoomIn());
                break;
            case nameof(ContentGraphEditorViewModel.ZoomOutRequest):
                QueueCameraMove(() => Editor.ZoomOut());
                break;
        }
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
        if (DataContext is not ContentGraphEditorViewModel viewModel)
            return;
        switch (e.Key)
        {
            case Key.OemQuestion:
                FocusSearch();
                e.Handled = true;
                break;
            case Key.Escape:
                viewModel.ClearSelection();
                viewModel.CancelConnection();
                e.Handled = true;
                break;
            case Key.Delete:
                if (viewModel.DeleteSelectionCommand.CanExecute(null))
                    viewModel.DeleteSelectionCommand.Execute(null);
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
        if (DataContext is not ContentGraphEditorViewModel viewModel)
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

    private void OnNodePreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ContentGraphNodeViewModel node } element ||
            DataContext is not ContentGraphEditorViewModel viewModel)
        {
            return;
        }
        if (FindDataContext<ContentGraphAttachmentViewModel>(e.OriginalSource as DependencyObject) is not null)
            return;
        viewModel.SelectNode(node);
        if (e.ClickCount == 2 &&
            viewModel is DialogueGraphEditorViewModel { IsEntryLevel: true } dialogue)
        {
            dialogue.OpenConversation(node);
            e.Handled = true;
            return;
        }
        if (e.ChangedButton != MouseButton.Left)
            return;
        dragController.Begin(
            Editor,
            element,
            node.X,
            node.Y,
            e,
            (x, y) => node.LocationPoint = new ContentGraphPoint(x, y));
        e.Handled = true;
    }

    private void OnNodeMouseMove(object sender, MouseEventArgs e) => dragController.Move(e);

    private void OnNodePreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!dragController.IsDragging)
            return;
        dragController.End();
        e.Handled = true;
    }

    private void OnNodeLostMouseCapture(object sender, MouseEventArgs e) => dragController.End();

    private void OnAttachmentMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ContentGraphAttachmentViewModel attachment } &&
            DataContext is ContentGraphEditorViewModel viewModel)
        {
            viewModel.SelectAttachment(attachment);
            e.Handled = true;
        }
    }

    private void OnConnectionMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ContentGraphEdgeViewModel edge } &&
            DataContext is ContentGraphEditorViewModel viewModel)
        {
            viewModel.SelectEdge(edge);
            e.Handled = true;
        }
    }

    private void OnEditorMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not ContentGraphEditorViewModel viewModel || !viewModel.HasPendingConnection)
            return;
        var element = Mouse.DirectlyOver as DependencyObject;
        var connector = FindDataContext<ContentGraphConnectorViewModel>(element);
        if (connector is not null)
        {
            viewModel.CompleteConnection(connector);
            return;
        }
        var node = FindDataContext<ContentGraphNodeViewModel>(element);
        if (node is not null)
        {
            if (viewModel.PendingConnectionFromOutput)
                viewModel.CompleteConnectionToNode(node.Id);
            else
                viewModel.CompleteConnection(node.InputConnector);
            return;
        }
        viewModel.CompleteConnectionOnEmpty(new ContentGraphPoint(Editor.MouseLocation.X, Editor.MouseLocation.Y));
    }

    private void OnMinimapZoom(object sender, ZoomEventArgs e) =>
        Editor.ZoomAtPosition(e.Zoom, e.Location);

    private void QueueCameraMove(Action move) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => ApplyCameraMove(move));

    private void ApplyCameraMove(Action move)
    {
        if (DataContext is not ContentGraphEditorViewModel viewModel)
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

    private static T? FindDataContext<T>(DependencyObject? element)
        where T : class
    {
        var current = element;
        while (current is not null)
        {
            if (current is FrameworkElement { DataContext: T match })
                return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    private static EditorGestures CreateEditableGestures()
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
        gestures.Connection.Disconnect.Unbind();
        gestures.Connection.Split.Unbind();
        gestures.Connection.Selection.Unbind();
        gestures.Connector.Disconnect.Unbind();
        gestures.Editor.Pan.Value = new AnyGesture(
            new Nodify.Interactivity.MouseGesture(MouseAction.RightClick),
            new Nodify.Interactivity.MouseGesture(MouseAction.MiddleClick),
            new Nodify.Interactivity.MouseGesture(MouseAction.LeftClick, Key.Space));
        gestures.Editor.ZoomModifierKey = ModifierKeys.None;
        return gestures;
    }
}

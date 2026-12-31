using Nodify.Events;
using Nodify.Interactivity;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace NullByte.Presentation.Interfaces.Enhanced.Views.NetworkMap;

public partial class NetworkMapPageView : UserControl
{
    private NetworkMapPageViewModel? subscribedViewModel;

    public NetworkMapPageView()
    {
        InitializeComponent();
        Editor.InputGestures = CreateReadOnlyGestures();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => AttachViewModel(DataContext as NetworkMapPageViewModel);

    private void OnUnloaded(object sender, RoutedEventArgs e) => DetachViewModel();

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsLoaded)
            return;
        DetachViewModel();
        AttachViewModel(e.NewValue as NetworkMapPageViewModel);
    }

    private void AttachViewModel(NetworkMapPageViewModel? viewModel)
    {
        if (ReferenceEquals(subscribedViewModel, viewModel))
            return;
        DetachViewModel();
        subscribedViewModel = viewModel;
        if (subscribedViewModel is not null)
            subscribedViewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void DetachViewModel()
    {
        if (subscribedViewModel is not null)
            subscribedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        subscribedViewModel = null;
    }

    // G/L view switching, Ctrl+F search focus and '/' refocus. View-level
    // shortcuts only; they never fire while the user is typing.
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not NetworkMapPageViewModel viewModel)
            return;

        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            FocusSearch();
            e.Handled = true;
            return;
        }

        if (Keyboard.FocusedElement is TextBox or ComboBox)
            return;

        if (IsFocusInEditor() && HandleEditorKey(viewModel, e))
            return;

        switch (e.Key)
        {
            case Key.G:
                viewModel.ShowGraphCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.L:
                viewModel.ShowListCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.OemQuestion:
                if (viewModel.IsListView)
                {
                    FocusSearch();
                    e.Handled = true;
                }
                break;
        }
    }

    // Graph keyboard semantics (selection by adjacency, Enter connects) live
    // here because focus itself is view state; the traversal is the VM's.
    private bool HandleEditorKey(NetworkMapPageViewModel viewModel, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Left:
            case Key.Right:
            case Key.Up:
            case Key.Down:
                if (viewModel.TrySelectNeighbourByKeyboard(ToDirection(e.Key), GetFocusedNode()))
                {
                    FocusNodeButton(viewModel.SelectedServer);
                    e.Handled = true;
                }
                return e.Handled;
            case Key.Enter:
                var focusedNode = GetFocusedNode();
                if (focusedNode is not null && viewModel.SelectedServer?.ServerId != focusedNode.ServerId)
                    viewModel.SelectServerCommand.Execute(focusedNode);
                else if (viewModel.CanConnect)
                    viewModel.ConnectToSelectedCommand.Execute(null);
                e.Handled = true;
                return true;
            case Key.Escape:
                viewModel.ClearSelectionCommand.Execute(null);
                e.Handled = true;
                return true;
            case Key.F:
                viewModel.CentreOnCurrentCommand.Execute(null);
                e.Handled = true;
                return true;
            case Key.OemPlus:
            case Key.Add:
                viewModel.ZoomInCommand.Execute(null);
                e.Handled = true;
                return true;
            case Key.OemMinus:
            case Key.Subtract:
                viewModel.ZoomOutCommand.Execute(null);
                e.Handled = true;
                return true;
            default:
                return false;
        }
    }

    private static NetworkMapDirection ToDirection(Key key) => key switch
    {
        Key.Left => NetworkMapDirection.Left,
        Key.Right => NetworkMapDirection.Right,
        Key.Up => NetworkMapDirection.Up,
        Key.Down => NetworkMapDirection.Down,
        _ => NetworkMapDirection.Right
    };

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not NetworkMapPageViewModel viewModel)
            return;

        if (e.Key == Key.Escape)
        {
            viewModel.SearchText = string.Empty;
            ServerList.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && viewModel.IsListView)
        {
            if (viewModel.SelectedServer is null && viewModel.VisibleServers.Count > 0)
                viewModel.SelectServerCommand.Execute(viewModel.VisibleServers[0]);
            ServerList.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            // Search-to-locate: select the first match; in the graph also centre on it.
            var query = viewModel.SearchText.Trim();
            if (query.Length > 0)
            {
                var match = viewModel.AllServers.FirstOrDefault(node =>
                    node.Hostname.Contains(query, StringComparison.OrdinalIgnoreCase));
                if (match is not null)
                {
                    viewModel.SelectServerCommand.Execute(match);
                    if (!viewModel.IsListView)
                        viewModel.CentreOnNode(match);
                }
            }
            e.Handled = true;
        }
    }

    private void OnServerListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not NetworkMapPageViewModel viewModel)
            return;
        if (e.AddedItems.Count != 1 || e.AddedItems[0] is not NetworkMapNodeViewModel node)
            return;
        if (viewModel.SelectedServer?.ServerId == node.ServerId)
            return;
        viewModel.SelectServerCommand.Execute(node);
    }

    private void OnServerListKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not NetworkMapPageViewModel viewModel)
            return;
        if (e.Key != Key.Enter)
            return;
        if (!viewModel.CanConnect)
            return;
        viewModel.ConnectToSelectedCommand.Execute(null);
        e.Handled = true;
    }

    private void OnMinimapZoom(object sender, ZoomEventArgs e) =>
        Editor.ZoomAtPosition(e.Zoom, e.Location);

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DataContext is not NetworkMapPageViewModel viewModel)
            return;

        switch (e.PropertyName)
        {
            case nameof(NetworkMapPageViewModel.IsListView) when viewModel.IsListView:
                // Defer until the list surface becomes visible.
                Dispatcher.BeginInvoke(DispatcherPriority.Background, FocusSearch);
                break;
            case nameof(NetworkMapPageViewModel.IsListView):
                // Return to the graph with keyboard focus on the selected node
                // (the editor itself is excluded from Tab navigation).
                Dispatcher.BeginInvoke(DispatcherPriority.Background,
                    () => FocusNodeButton(viewModel.SelectedServer ?? viewModel.InspectorServer));
                break;
            case nameof(NetworkMapPageViewModel.SelectedServer)
                when viewModel.IsListView
                && viewModel.SelectedServer is not null
                && viewModel.VisibleServers.Contains(viewModel.SelectedServer):
                var selected = viewModel.SelectedServer;
                Dispatcher.BeginInvoke(DispatcherPriority.Background, () => ServerList.ScrollIntoView(selected));
                break;
            case nameof(NetworkMapPageViewModel.FitRequest):
                QueueCameraMove(() => Editor.FitToScreen());
                break;
            case nameof(NetworkMapPageViewModel.CentreRequest):
                QueueCameraMove(() =>
                {
                    Editor.BringIntoView(new Point(viewModel.CentrePoint.X, viewModel.CentrePoint.Y), animated: false);
                    FocusNodeButton(viewModel.CentreNode);
                });
                break;
            case nameof(NetworkMapPageViewModel.ZoomInRequest):
                QueueCameraMove(() => Editor.ZoomIn());
                break;
            case nameof(NetworkMapPageViewModel.ZoomOutRequest):
                QueueCameraMove(() => Editor.ZoomOut());
                break;
        }
    }

    // Defer to Background priority so the editor has been arranged (non-zero
    // size) by the time a fit/centre request issued during load is applied.
    private void QueueCameraMove(Action move) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => ApplyCameraMove(move));

    // Programmatic camera operations must not count as manual movement.
    private void ApplyCameraMove(Action move)
    {
        if (DataContext is not NetworkMapPageViewModel viewModel)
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

    private bool IsFocusInEditor()
    {
        DependencyObject? current = Keyboard.FocusedElement as DependencyObject;
        while (current is not null)
        {
            if (ReferenceEquals(current, Editor))
                return true;
            current = VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    private NetworkMapNodeViewModel? GetFocusedNode()
    {
        for (DependencyObject? current = Keyboard.FocusedElement as DependencyObject; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is Button button && Equals(button.Tag, "NetworkMapNode") && button.DataContext is NetworkMapNodeViewModel node)
                return node;
        }

        return null;
    }

    private void FocusNodeButton(NetworkMapNodeViewModel? node)
    {
        if (node is null)
            return;
        var button = FindNodeButton(Editor, node);
        button?.Focus();
    }

    private static Button? FindNodeButton(DependencyObject root, NetworkMapNodeViewModel node)
    {
        var childCount = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < childCount; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is Button { Tag: "NetworkMapNode" } button
                && button.DataContext is NetworkMapNodeViewModel buttonNode
                && buttonNode.ServerId == node.ServerId)
            {
                return button;
            }
            if (FindNodeButton(child, node) is { } found)
                return found;
        }

        return null;
    }

    private void FocusSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    /// <summary>
    /// Read-only gesture set for the graph editor: panning (right/middle/Space)
    /// and mouse-wheel zoom remain, every editing action is unbound, and
    /// selection/keyboard semantics stay in the view model via the view.
    /// </summary>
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
        // Wheel up/down zooms at the cursor without requiring Ctrl (Ctrl+wheel also remains valid).
        gestures.Editor.ZoomModifierKey = ModifierKeys.None;
        return gestures;
    }
}

using Nodify;
using Nodify.Interactivity;
using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Graph;
using NullByte.Presentation.Shared.Controls;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

[Collection("ContentEditorViews")]
public sealed class ContentUnlockGraphViewTests
{
    private static (ContentUnlockGraphView View, UnlockGraphViewModel Graph) CreateView()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);
        var graph = new UnlockGraphViewModel(workspace, _ => { });
        var view = new ContentUnlockGraphView { DataContext = graph }.WithTheme();
        return (view, graph);
    }

    private static void Layout(FrameworkElement host)
    {
        host.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    }

    [Fact]
    public void ContentUnlockGraphView_BindsSearchCameraGraphAndMinimap()
    {
        StaTestRunner.Run(() =>
        {
            var (view, graph) = CreateView();
            var host = new Grid { Width = 1200, Height = 800 };
            host.Children.Add(view);
            host.Measure(new Size(1200, 800));
            host.Arrange(new Rect(0, 0, 1200, 800));
            Layout(host);

            var search = Assert.IsType<TextBox>(view.FindName("GraphSearchBox"));
            Assert.Equal("SearchText", BindingOperations.GetBinding(search, TextBox.TextProperty)?.Path.Path);
            Assert.Same(view.FindResource("EnhancedTextBoxStyle"), search.Style);
            var clearButton = Assert.IsType<Button>(view.FindName("GraphSearchClearButton"));
            graph.SearchText = "brutessh";
            Layout(host);
            Assert.Equal(Visibility.Visible, clearButton.Visibility);
            clearButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(string.Empty, graph.SearchText);
            Assert.Equal(string.Empty, search.Text);
            Assert.NotNull(view.FindResource("ScrollBarThumbStyle"));
            var editor = Assert.IsType<NodifyEditor>(view.FindName("Editor"));
            Assert.Equal("Nodes", BindingOperations.GetBinding(editor, NodifyEditor.ItemsSourceProperty)?.Path.Path);
            Assert.Equal("Edges", BindingOperations.GetBinding(editor, NodifyEditor.ConnectionsProperty)?.Path.Path);
            Assert.Equal("ViewportLocation", BindingOperations.GetBinding(editor, NodifyEditor.ViewportLocationProperty)?.Path.Path);
            Assert.Equal("ViewportZoom", BindingOperations.GetBinding(editor, NodifyEditor.ViewportZoomProperty)?.Path.Path);
            var layoutButton = Assert.IsType<Button>(view.FindName("UnlockGraphLayoutButton"));
            Assert.Equal("LayoutCommand", BindingOperations.GetBinding(layoutButton, Button.CommandProperty)?.Path.Path);
            var filterList = Assert.IsType<ItemsControl>(view.FindName("UnlockGraphFilterList"));
            Assert.Equal("NodeFilters", BindingOperations.GetBinding(filterList, ItemsControl.ItemsSourceProperty)?.Path.Path);
            var gestures = Assert.IsType<EditorGestures>(editor.InputGestures);
            Assert.Equal(ModifierKeys.None, gestures.Editor.ZoomModifierKey);
            Assert.NotNull(view.FindName("GraphMinimap"));
            Assert.NotNull(view.FindResource("UnlockGraphConnectionStyle"));
            Assert.NotNull(view.FindResource("NodifyEditor.BackgroundColor"));
            Assert.True(view.ActualWidth > 0d);
            Assert.True(view.ActualHeight > 0d);
            Assert.True(view.ActualWidth <= 1200.5);
            Assert.True(view.ActualHeight <= 800.5);
            Assert.NotEmpty(graph.Nodes);
            Assert.NotEmpty(graph.Edges);
        });
    }

    [Fact]
    public void ContentUnlockGraphView_MouseWheel_ZoomsGraphAtCursor()
    {
        StaTestRunner.Run(() =>
        {
            var (view, _) = CreateView();
            var host = new Grid { Width = 1200, Height = 800 };
            host.Children.Add(view);
            host.Measure(new Size(1200, 800));
            host.Arrange(new Rect(0, 0, 1200, 800));
            Layout(host);
            var editor = Assert.IsType<NodifyEditor>(view.FindName("Editor"));
            editor.ViewportZoom = 1.0;
            var before = editor.ViewportZoom;
            var args = new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, 120)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = editor
            };

            editor.RaiseEvent(args);

            Assert.NotEqual(before, editor.ViewportZoom, 6);
        });
    }

    [Fact]
    public void ContentUnlockGraphView_ProvidesCameraAndSearchCommands()
    {
        StaTestRunner.Run(() =>
        {
            var (view, graph) = CreateView();
            var host = new Grid { Width = 1200, Height = 800 };
            host.Children.Add(view);
            host.Measure(new Size(1200, 800));
            host.Arrange(new Rect(0, 0, 1200, 800));
            Layout(host);

            graph.SearchText = "brutessh";
            graph.SelectFirstSearchMatch();
            var fitBefore = graph.FitRequest;
            graph.RequestFitCommand.Execute(null);
            Assert.Equal(fitBefore + 1, graph.FitRequest);
            Assert.NotNull(graph.SelectedNode);
            Assert.True(graph.CentreRequest > 0);
            Assert.False(graph.SearchNoMatch);
            Assert.False(string.IsNullOrWhiteSpace(graph.CountsText));
            Assert.NotNull(view.FindResource("PanelBorderBrush"));
        });
    }
}

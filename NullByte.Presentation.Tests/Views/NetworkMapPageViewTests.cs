using Nodify;
using Nodify.Interactivity;
using NullByte.Presentation.Interfaces.Enhanced.Controls;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;
using NullByte.Presentation.Interfaces.Enhanced.Views;
using NullByte.Presentation.Interfaces.Enhanced.Views.NetworkMap;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

public sealed class NetworkMapPageViewTests
{
    private static NetworkMapPageView CreateView(NetworkMapTestHost host, out NetworkMapPageViewModel page)
    {
        page = host.CreatePage();
        page.ActivateAsync().GetAwaiter().GetResult();
        return new NetworkMapPageView { DataContext = page }.WithTheme();
    }

    private static void Layout(FrameworkElement host)
    {
        host.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    }

    [Fact]
    public void NetworkMapPageView_HeaderToolbarsAndInspectorUsePageBindings()
    {
        StaTestRunner.Run(() =>
        {
            using var testHost = new NetworkMapTestHost();
            var view = CreateView(testHost, out var page);
            using var _ = page;
            var host = new Grid { Width = 1200, Height = 800 };
            host.Children.Add(view);
            host.Measure(new Size(1200, 800));
            host.Arrange(new Rect(0, 0, 1200, 800));
            Layout(host);

            var header = Assert.IsType<PageHeaderView>(view.FindName("PageHeader"));
            Assert.Equal("Header", BindingOperations.GetBinding(header, PageHeaderView.HeaderProperty)?.Path.Path);
            Assert.Same(page.Header, header.Header);

            var counts = Assert.IsType<TextBlock>(header.RightContent);
            Assert.Same(page, counts.DataContext);
            Assert.Equal("CountsText", BindingOperations.GetBinding(counts, TextBlock.TextProperty)?.Path.Path);

            var search = Assert.IsType<TextBox>(view.FindName("SearchBox"));
            Assert.Equal("SearchText", BindingOperations.GetBinding(search, TextBox.TextProperty)?.Path.Path);
            var toggle = Assert.IsType<ToggleButton>(FindFirstToggle(view));
            Assert.NotNull(toggle.Style);

            var list = Assert.IsType<ListBox>(view.FindName("ServerList"));
            Assert.Equal("VisibleServers", BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path.Path);
            Assert.True(VirtualizingPanel.GetIsVirtualizing(list));
            Assert.True(ScrollViewer.GetCanContentScroll(list));

            var editor = Assert.IsType<NodifyEditor>(view.FindName("Editor"));
            var gestures = Assert.IsType<EditorGestures>(editor.InputGestures);
            Assert.Equal(ModifierKeys.None, gestures.Editor.ZoomModifierKey);
            Assert.NotNull(view.FindName("GraphMinimap"));
            Assert.NotNull(view.FindName("DetailsPanel"));
            Assert.NotNull(list.ItemContainerStyle);
            Assert.NotNull(view.FindResource("NetworkMapToggleStyle"));
            Assert.NotNull(view.FindResource("NetworkMapConnectionStyle"));
            Assert.NotNull(view.FindResource("NodifyEditor.BackgroundColor"));
            Assert.Equal(1200d, view.ActualWidth, 0);
            Assert.Equal(800d, view.ActualHeight, 0);
        });
    }

    [Fact]
    public void NetworkMapPageView_At1200x800_ShowsFullWindowSurfacesWithinBounds()
    {
        StaTestRunner.Run(() =>
        {
            using var testHost = new NetworkMapTestHost();
            var view = CreateView(testHost, out var page);
            using var _ = page;
            var host = new Grid { Width = 1200, Height = 800 };
            host.Children.Add(view);
            host.Measure(new Size(1200, 800));
            host.Arrange(new Rect(0, 0, 1200, 800));
            Layout(host);

            Assert.True(view.ActualWidth > 0d);
            Assert.True(view.ActualHeight > 0d);
            Assert.True(view.ActualWidth <= 1200d + 0.5d);
            Assert.True(view.ActualHeight <= 800d + 0.5d);

            var search = Assert.IsType<TextBox>(view.FindName("SearchBox"));
            Assert.True(search.ActualWidth > 0d);
            var list = Assert.IsType<ListBox>(view.FindName("ServerList"));
            Assert.True(list.ActualWidth > 0d);
            Assert.True(list.ActualHeight > 0d);
            Assert.True(list.ActualWidth <= 900d);
        });
    }

    [Fact]
    public void NetworkMapPageView_MouseWheel_ZoomsGraphAtCursor()
    {
        StaTestRunner.Run(() =>
        {
            using var testHost = new NetworkMapTestHost();
            var view = CreateView(testHost, out var page);
            using var _ = page;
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
    public void EnhancedShellView_NetworkMapRailTabAndHostBindToShellState()
    {
        StaTestRunner.Run(() =>
        {
            var shellView = new EnhancedShellView();
            var tab = Assert.IsType<NavigationTabButton>(shellView.FindName("NetworkMapTab"));
            Assert.Equal("ShowNetworkMapCommand", BindingOperations.GetBinding(tab, NavigationTabButton.CommandProperty)?.Path.Path);
            Assert.Equal("IsNetworkMapVisible", BindingOperations.GetBinding(tab, UIElement.VisibilityProperty)?.Path.Path);

            var pageView = Assert.IsType<NetworkMapPageView>(shellView.FindName("NetworkMapView"));
            Assert.Equal("NetworkMap", BindingOperations.GetBinding(pageView, FrameworkElement.DataContextProperty)?.Path.Path);
            Assert.Equal(
                "DataContext.IsNetworkMapPage",
                BindingOperations.GetBinding(pageView, UIElement.VisibilityProperty)?.Path.Path);
        });
    }

    private static ToggleButton? FindFirstToggle(DependencyObject root)
    {
        for (var index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, index);
            if (child is ToggleButton toggle)
                return toggle;
            var nested = FindFirstToggle(child);
            if (nested is not null)
                return nested;
        }
        return null;
    }
}

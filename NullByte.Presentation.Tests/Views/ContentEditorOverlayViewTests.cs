using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.Shared.Controls;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

public sealed class ContentEditorOverlayViewTests
{
    private static ContentEditorHostViewModel CreateHost()
    {
        var host = new ContentEditorHostViewModel(ContentLoader.DefaultDirectory);
        host.OpenCommand.Execute(null);
        return host;
    }

    [Fact]
    public void ContentEditorOverlay_BindsNavigationOverviewDetailsAndDiagnostics()
    {
        StaTestRunner.Run(() =>
        {
            var host = CreateHost();
            var view = new ContentEditorOverlay { DataContext = host }.WithTheme();
            var root = new Grid { Width = 1200, Height = 800 };
            root.Children.Add(view);
            root.Measure(new Size(1200, 800));
            root.Arrange(new Rect(0, 0, 1200, 800));
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            Assert.Equal(Visibility.Visible, view.Visibility);
            var types = Assert.IsType<ListBox>(view.FindName("ContentTypeList"));
            Assert.Equal("Editor.ContentTypes", BindingOperations.GetBinding(types, ItemsControl.ItemsSourceProperty)?.Path.Path);
            Assert.Equal("Editor.SelectedContentType", BindingOperations.GetBinding(types, Selector.SelectedItemProperty)?.Path.Path);
            var search = Assert.IsType<TextBox>(view.FindName("SearchBox"));
            Assert.Equal("Editor.SearchText", BindingOperations.GetBinding(search, TextBox.TextProperty)?.Path.Path);
            var overview = Assert.IsType<ListBox>(view.FindName("OverviewList"));
            Assert.Equal("Editor.OverviewItems", BindingOperations.GetBinding(overview, ItemsControl.ItemsSourceProperty)?.Path.Path);
            Assert.Equal("Editor.SelectedDefinition", BindingOperations.GetBinding(overview, Selector.SelectedItemProperty)?.Path.Path);
            var diagnosticsList = Assert.IsType<ListBox>(view.FindName("DiagnosticsList"));
            Assert.Equal("Editor.Diagnostics", BindingOperations.GetBinding(
                diagnosticsList,
                ItemsControl.ItemsSourceProperty)?.Path.Path);
            Assert.Equal("Editor.SelectedDiagnostic", BindingOperations.GetBinding(
                diagnosticsList,
                Selector.SelectedItemProperty)?.Path.Path);
            Assert.Equal("Editor.ValidationSummary", BindingOperations.GetBinding(
                Assert.IsType<TextBlock>(view.FindName("ValidationSummaryText")),
                TextBlock.TextProperty)?.Path.Path);
            Assert.Equal("PublishStatus", BindingOperations.GetBinding(
                Assert.IsType<TextBlock>(view.FindName("PublishStatusText")),
                TextBlock.TextProperty)?.Path.Path);
            Assert.Equal("PublishCommand", BindingOperations.GetBinding(
                Assert.IsType<Button>(view.FindName("PublishButton")),
                Button.CommandProperty)?.Path.Path);
            Assert.Equal("Editor.CreateDefinitionCommand", BindingOperations.GetBinding(
                Assert.IsType<Button>(view.FindName("NewDefinitionButton")),
                Button.CommandProperty)?.Path.Path);
            Assert.Equal("Editor.DuplicateDefinitionCommand", BindingOperations.GetBinding(
                Assert.IsType<Button>(view.FindName("DuplicateDefinitionButton")),
                Button.CommandProperty)?.Path.Path);
            Assert.Equal("Editor.DeleteDefinitionCommand", BindingOperations.GetBinding(
                Assert.IsType<Button>(view.FindName("DeleteDefinitionButton")),
                Button.CommandProperty)?.Path.Path);
            Assert.Equal("CloseCommand", BindingOperations.GetBinding(
                Assert.IsType<Button>(view.FindName("CloseButton")),
                Button.CommandProperty)?.Path.Path);
            Assert.Equal("Editor.ShowStructuredEditorCommand", BindingOperations.GetBinding(
                Assert.IsType<Button>(view.FindName("StructuredModeButton")),
                Button.CommandProperty)?.Path.Path);
            Assert.Equal("Editor.ShowJsonEditorCommand", BindingOperations.GetBinding(
                Assert.IsType<Button>(view.FindName("JsonModeButton")),
                Button.CommandProperty)?.Path.Path);
            Assert.Equal("Editor.ShowUnlockGraphCommand", BindingOperations.GetBinding(
                Assert.IsType<Button>(view.FindName("UnlockGraphButton")),
                Button.CommandProperty)?.Path.Path);
            Assert.IsType<ContentUnlockGraphView>(view.FindName("UnlockGraphPanel"));
            Assert.IsType<EventRuleEditorView>(view.FindName("EventRuleEditorPanel"));
            Assert.NotNull(view.FindResource("ScrollBarThumbStyle"));
            Assert.NotNull(view.FindResource(typeof(ScrollBar)));
            Assert.Equal("Editor.JsonEditor.FormatCommand", BindingOperations.GetBinding(
                Assert.IsType<Button>(view.FindName("FormatJsonButton")),
                Button.CommandProperty)?.Path.Path);
            Assert.Equal("Editor.IsJsonMode", BindingOperations.GetBinding(
                Assert.IsType<Border>(view.FindName("JsonEditorPanel")),
                UIElement.VisibilityProperty)?.Path.Path);
            Assert.IsType<ICSharpCode.AvalonEdit.TextEditor>(view.FindName("JsonTextEditor"));
            Assert.IsType<TextBox>(view.FindName("JsonSearchBox"));
            Assert.IsType<Button>(view.FindName("FindJsonButton"));
            Assert.Equal(1200d, view.ActualWidth, 0);
            Assert.Equal(800d, view.ActualHeight, 0);
        });
    }

    [Fact]
    public void ContentEditorOverlay_EditingDefinition_KeepsOverviewSelection()
    {
        StaTestRunner.Run(() =>
        {
            var host = CreateHost();
            var view = new ContentEditorOverlay { DataContext = host }.WithTheme();
            var root = new Grid { Width = 1200, Height = 800 };
            root.Children.Add(view);
            root.Measure(new Size(1200, 800));
            root.Arrange(new Rect(0, 0, 1200, 800));
            root.UpdateLayout();
            var editor = host.Editor!;
            editor.SelectedContentType = editor.ContentTypes.Single(item =>
                item.Registration.Identifier == "activities.courses");
            var selected = editor.OverviewItems.Single(item => item.Identity == "algorithms");
            editor.SelectedDefinition = selected;
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            var overview = Assert.IsType<ListBox>(view.FindName("OverviewList"));
            Assert.Same(selected, overview.SelectedItem);

            var definitionEditor = Assert.IsType<ContentDefinitionEditorViewModel>(editor.DefinitionEditor);
            definitionEditor.FindField("name")!.Value = "Algorithms Updated";
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            Assert.Same(selected, editor.SelectedDefinition);
            Assert.Same(selected, overview.SelectedItem);
            Assert.Same(definitionEditor, editor.DefinitionEditor);
        });
    }

    [Fact]
    public void ContentEditorOverlay_JsonMode_SynchronizesAvalonEditorText()
    {
        StaTestRunner.Run(() =>
        {
            var host = CreateHost();
            var view = new ContentEditorOverlay { DataContext = host };
            var editor = Assert.IsType<ICSharpCode.AvalonEdit.TextEditor>(view.FindName("JsonTextEditor"));

            host.Editor!.ShowJsonEditorCommand.Execute(null);

            Assert.Equal(host.Editor.JsonEditor!.Text, editor.Text);
            Assert.False(editor.IsReadOnly);
            host.Editor.ShowStructuredEditorCommand.Execute(null);
            host.Editor.ShowJsonEditorCommand.Execute(null);
            Assert.False(editor.IsReadOnly);
            var original = editor.Text;
            editor.Text = "{\n  \"entries\": [";
            Assert.False(host.Editor.JsonEditor.IsValid);
            Assert.Equal(original, host.Editor.Workspace.FindDocumentBySection("narrative.entries")!.Serialize());
            editor.Text = original;
            Assert.True(host.Editor.JsonEditor.IsValid);
        });
    }

    [Fact]
    public void ContentEditorOverlay_JsonMode_SwitchesVisiblePanel()
    {
        StaTestRunner.Run(() =>
        {
            var host = CreateHost();
            var view = new ContentEditorOverlay { DataContext = host }.WithTheme();
            var root = new Grid { Width = 1200, Height = 800 };
            root.Children.Add(view);
            host.Editor!.ShowJsonEditorCommand.Execute(null);
            root.Measure(new Size(1200, 800));
            root.Arrange(new Rect(0, 0, 1200, 800));
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            var structured = Assert.IsType<Border>(view.FindName("StructuredOverviewPanel"));
            var json = Assert.IsType<Border>(view.FindName("JsonEditorPanel"));
            var editor = Assert.IsType<ICSharpCode.AvalonEdit.TextEditor>(view.FindName("JsonTextEditor"));
            Assert.Equal(Visibility.Collapsed, structured.Visibility);
            Assert.Equal(Visibility.Visible, json.Visibility);
            Assert.True(editor.IsEnabled);
            Assert.True(editor.IsHitTestVisible);
            Assert.True(editor.TextArea.IsEnabled);
            Assert.True(editor.TextArea.Focusable);
            Assert.True(editor.TextArea.ReadOnlySectionProvider.CanInsert(0));
            Assert.True(editor.TextArea.ReadOnlySectionProvider.CanInsert(editor.Document.TextLength));
            Assert.True(editor.TextArea.ReadOnlySectionProvider.CanInsert(Math.Min(10, editor.Document.TextLength)));
        });
    }

    [Fact]
    public void ContentEditorOverlay_JsonMode_AcceptsTextInputThroughTextArea()
    {
        StaTestRunner.Run(() =>
        {
            var host = CreateHost();
            var view = new ContentEditorOverlay { DataContext = host };
            var editor = Assert.IsType<ICSharpCode.AvalonEdit.TextEditor>(view.FindName("JsonTextEditor"));
            host.Editor!.ShowJsonEditorCommand.Execute(null);
            var original = editor.Text;

            editor.TextArea.Caret.Offset = original.Length;
            editor.TextArea.PerformTextInput(" ");

            Assert.NotEqual(original, editor.Text);
            Assert.Equal(editor.Text, host.Editor.JsonEditor!.Text);
            Assert.False(editor.IsReadOnly);
            Assert.False(editor.TextArea.ReadOnlySectionProvider.CanInsert(0) == false &&
                editor.TextArea.ReadOnlySectionProvider.CanInsert(editor.Document.TextLength) == false);
        });
    }

    [Fact]
    public void TerminalSurface_ClickInsideContentEditor_DoesNotStealKeyboardFocus()
    {
        StaTestRunner.Run(() =>
        {
            var game = new FakeGame();
            using var terminalViewModel = new TerminalViewModel(
                game,
                new FakeTerminal(),
                new ImmediateDispatcher(),
                new TerminalCommandCatalog([]),
                new TerminalCompletionContext(game));
            var host = CreateHost();
            var overlay = new ContentEditorOverlay { DataContext = host }.WithTheme();
            var root = new Grid();
            root.Children.Add(new TerminalSurface { Terminal = terminalViewModel });
            root.Children.Add(overlay);
            var window = new Window
            {
                Width = 800,
                Height = 600,
                Left = -2000,
                Top = -2000,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None,
                Content = root
            };
            try
            {
                window.Show();
                host.Editor!.ShowJsonEditorCommand.Execute(null);
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                overlay.FocusEditor();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                var editor = Assert.IsType<ICSharpCode.AvalonEdit.TextEditor>(overlay.FindName("JsonTextEditor"));
                Assert.True(editor.TextArea.IsKeyboardFocused);

                window.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                {
                    RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent,
                    Source = editor
                });
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

                Assert.True(editor.TextArea.IsKeyboardFocused);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void ContentEditorOverlay_EventRulesAndUnlockGraph_ShowSpecializedSurfaces()
    {
        StaTestRunner.Run(() =>
        {
            var host = CreateHost();
            var view = new ContentEditorOverlay { DataContext = host }.WithTheme();
            var root = new Grid { Width = 1200, Height = 800 };
            root.Children.Add(view);
            root.Measure(new Size(1200, 800));
            root.Arrange(new Rect(0, 0, 1200, 800));
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            var editor = host.Editor!;
            editor.SelectedContentType = editor.ContentTypes.Single(item =>
                item.Registration.Identifier == "eventRules.rules");
            editor.SelectedDefinition = editor.OverviewItems.Single(item =>
                item.Identity == "rules.evaluate-faction-invitations");
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            var generic = Assert.IsType<Grid>(view.FindName("GenericDefinitionPanel"));
            var specialized = Assert.IsType<EventRuleEditorView>(view.FindName("EventRuleEditorPanel"));
            Assert.Equal(Visibility.Collapsed, generic.Visibility);
            Assert.Equal(Visibility.Visible, specialized.Visibility);
            Assert.NotNull(specialized.DataContext);
            Assert.Equal("rules.evaluate-faction-invitations", Assert.IsType<NullByte.Presentation.ContentEditor.EventRules.EventRuleEditorViewModel>(specialized.DataContext).Id);

            editor.ShowUnlockGraphCommand.Execute(null);
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            var graph = Assert.IsType<ContentUnlockGraphView>(view.FindName("UnlockGraphPanel"));
            var overview = Assert.IsType<Border>(view.FindName("StructuredOverviewPanel"));
            Assert.True(editor.IsUnlockGraphVisible);
            Assert.Equal(Visibility.Visible, graph.Visibility);
            Assert.Equal(Visibility.Collapsed, overview.Visibility);
            Assert.NotNull(graph.DataContext);
        });
    }

    [Fact]
    public void ContentEditorOverlay_ViewArchetypes_ShowGraphTableAndDialoguePanels()
    {
        StaTestRunner.Run(() =>
        {
            var host = CreateHost();
            var view = new ContentEditorOverlay { DataContext = host }.WithTheme();
            var root = new Grid { Width = 1200, Height = 800 };
            root.Children.Add(view);
            root.Measure(new Size(1200, 800));
            root.Arrange(new Rect(0, 0, 1200, 800));
            root.UpdateLayout();
            var editor = host.Editor!;

            editor.SelectedContentType = editor.ContentTypes.Single(item =>
                item.Registration.Identifier == "network.servers");
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            var graphPanel = Assert.IsType<Border>(view.FindName("GraphPanel"));
            var graphInspector = Assert.IsType<Border>(view.FindName("GraphInspectorPanel"));
            var overview = Assert.IsType<Border>(view.FindName("StructuredOverviewPanel"));
            var definition = Assert.IsType<Border>(view.FindName("DefinitionPanel"));
            var balancePanel = Assert.IsType<Border>(view.FindName("BalanceTablePanel"));
            var canvas = Assert.IsType<ContentGraphCanvasView>(view.FindName("GraphCanvas"));
            Assert.Equal(Visibility.Visible, graphPanel.Visibility);
            Assert.Equal(Visibility.Visible, graphInspector.Visibility);
            Assert.Equal(Visibility.Collapsed, overview.Visibility);
            Assert.Equal(Visibility.Collapsed, definition.Visibility);
            Assert.Equal(Visibility.Collapsed, balancePanel.Visibility);
            Assert.Same(editor.ActiveGraph, canvas.DataContext);
            var graphSearch = Assert.IsType<TextBox>(canvas.FindName("GraphSearchBox"));
            var graphClear = Assert.IsType<Button>(canvas.FindName("GraphSearchClearButton"));
            graphSearch.Text = "n00dles";
            root.UpdateLayout();
            Assert.Equal("n00dles", editor.ActiveGraph!.SearchText);
            Assert.Equal(Visibility.Visible, graphClear.Visibility);
            graphClear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            root.UpdateLayout();
            Assert.Equal(string.Empty, editor.ActiveGraph.SearchText);
            var layoutButton = Assert.IsType<Button>(canvas.FindName("GraphLayoutButton"));
            Assert.Equal("LayoutCommand", BindingOperations.GetBinding(layoutButton, Button.CommandProperty)?.Path.Path);
            Assert.NotNull(canvas.FindResource("ScrollBarThumbStyle"));

            editor.SelectedContentType = editor.ContentTypes.Single(item =>
                item.Registration.Identifier == "balance.balance");
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            Assert.Equal(Visibility.Visible, balancePanel.Visibility);
            Assert.Equal(Visibility.Collapsed, graphPanel.Visibility);
            Assert.Equal(Visibility.Collapsed, graphInspector.Visibility);
            Assert.Equal(Visibility.Collapsed, definition.Visibility);

            editor.SelectedContentType = editor.ContentTypes.Single(item =>
                item.Registration.Identifier == "narrative.dialogues");
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            var levelBar = Assert.IsType<Border>(view.FindName("DialogueLevelBar"));
            var back = Assert.IsType<Button>(view.FindName("DialogueBackButton"));
            var open = Assert.IsType<Button>(view.FindName("DialogueOpenButton"));
            var setRoot = Assert.IsType<Button>(view.FindName("DialogueSetRootButton"));
            Assert.Equal(Visibility.Visible, graphPanel.Visibility);
            Assert.Equal(Visibility.Visible, levelBar.Visibility);
            Assert.Equal("Editor.DialogueGraph.BackToEntryGraphCommand", BindingOperations.GetBinding(back, Button.CommandProperty)?.Path.Path);
            Assert.Equal("Editor.DialogueGraph.OpenConversationCommand", BindingOperations.GetBinding(open, Button.CommandProperty)?.Path.Path);
            Assert.Equal("Editor.DialogueGraph.SetAsRootCommand", BindingOperations.GetBinding(setRoot, Button.CommandProperty)?.Path.Path);
            Assert.True(editor.IsDialogueGraphView);
        });
    }

    [Fact]
    public void ContentEditorOverlay_SearchFields_ClearWithButtonAndEscape()
    {
        StaTestRunner.Run(() =>
        {
            var host = CreateHost();
            var view = new ContentEditorOverlay { DataContext = host }.WithTheme();
            var root = new Grid { Width = 1200, Height = 800 };
            root.Children.Add(view);
            root.Measure(new Size(1200, 800));
            root.Arrange(new Rect(0, 0, 1200, 800));
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            var editor = host.Editor!;
            var search = Assert.IsType<TextBox>(view.FindName("SearchBox"));
            var clearButton = Assert.IsType<Button>(view.FindName("SearchClearButton"));
            Assert.Equal(Visibility.Collapsed, clearButton.Visibility);

            search.Text = "old";
            root.UpdateLayout();
            Assert.Equal("old", editor.SearchText);
            Assert.Equal(Visibility.Visible, clearButton.Visibility);

            clearButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            root.UpdateLayout();

            Assert.Equal(string.Empty, search.Text);
            Assert.Equal(string.Empty, editor.SearchText);
            Assert.Equal(Visibility.Collapsed, clearButton.Visibility);

            search.Text = "escape-me";
            Assert.Equal("escape-me", editor.SearchText);
            using var source = new HwndSource(new HwndSourceParameters("ContentEditorSearchKeyTest"));
            search.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Escape)
            {
                RoutedEvent = UIElement.KeyDownEvent
            });

            Assert.Equal(string.Empty, search.Text);
            Assert.Equal(string.Empty, editor.SearchText);

            editor.ShowJsonEditorCommand.Execute(null);
            var jsonSearch = Assert.IsType<TextBox>(view.FindName("JsonSearchBox"));
            var jsonClear = Assert.IsType<Button>(view.FindName("JsonSearchClearButton"));
            jsonSearch.Text = "needle";
            root.UpdateLayout();
            Assert.Equal(Visibility.Visible, jsonClear.Visibility);
            jsonClear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(string.Empty, jsonSearch.Text);
            Assert.Equal(Visibility.Collapsed, jsonClear.Visibility);

            jsonSearch.Text = "escape-me";
            jsonSearch.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Escape)
            {
                RoutedEvent = UIElement.KeyDownEvent
            });
            Assert.Equal(string.Empty, jsonSearch.Text);
        });
    }

    [Fact]
    public void ContentEditorOverlay_JsonEditor_ShowsVerticalScrollBar()
    {
        StaTestRunner.Run(() =>
        {
            var host = CreateHost();
            var view = new ContentEditorOverlay { DataContext = host }.WithTheme();
            var root = new Grid { Width = 1200, Height = 800 };
            root.Children.Add(view);
            root.Measure(new Size(1200, 800));
            root.Arrange(new Rect(0, 0, 1200, 800));
            root.UpdateLayout();
            host.Editor!.ShowJsonEditorCommand.Execute(null);
            var jsonEditor = Assert.IsType<ICSharpCode.AvalonEdit.TextEditor>(view.FindName("JsonTextEditor"));
            jsonEditor.Text = string.Join('\n', Enumerable.Range(0, 200).Select(index => $"{{\"line\": {index}}}"));
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            Assert.Equal(ScrollBarVisibility.Visible, jsonEditor.VerticalScrollBarVisibility);
            var scrollBars = FindVisualChildren<ScrollBar>(jsonEditor).ToArray();
            Assert.Contains(scrollBars, bar =>
                bar.Orientation == Orientation.Vertical &&
                bar.Visibility == Visibility.Visible &&
                bar.ActualWidth > 0);
        });
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
                yield return match;
            foreach (var descendant in FindVisualChildren<T>(child))
                yield return descendant;
        }
    }

    [Fact]
    public void ContentEditorOverlay_DefinitionAndDiagnosticsPanels_CollapseAndExpand()
    {
        StaTestRunner.Run(() =>
        {
            var host = CreateHost();
            var view = new ContentEditorOverlay { DataContext = host }.WithTheme();
            var root = new Grid { Width = 1200, Height = 800 };
            root.Children.Add(view);
            root.Measure(new Size(1200, 800));
            root.Arrange(new Rect(0, 0, 1200, 800));
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            var editor = host.Editor!;

            var definition = Assert.IsType<Border>(view.FindName("DefinitionPanel"));
            var strip = Assert.IsType<Border>(view.FindName("DefinitionPanelCollapsedStrip"));
            var collapse = Assert.IsType<Button>(view.FindName("DefinitionCollapseButton"));
            var expand = Assert.IsType<Button>(view.FindName("DefinitionExpandButton"));
            var diagnostics = Assert.IsType<Border>(view.FindName("DiagnosticsPanel"));
            var diagnosticsList = Assert.IsType<ListBox>(view.FindName("DiagnosticsList"));
            var diagnosticsToggle = Assert.IsType<Button>(view.FindName("DiagnosticsToggleButton"));
            Assert.Equal(Visibility.Visible, definition.Visibility);
            Assert.Equal(Visibility.Collapsed, strip.Visibility);
            Assert.Equal("Editor.ToggleDefinitionPanelCommand", BindingOperations.GetBinding(collapse, Button.CommandProperty)?.Path.Path);
            Assert.Equal("Editor.ToggleDefinitionPanelCommand", BindingOperations.GetBinding(expand, Button.CommandProperty)?.Path.Path);
            Assert.Equal("Editor.ToggleDiagnosticsPanelCommand", BindingOperations.GetBinding(diagnosticsToggle, Button.CommandProperty)?.Path.Path);
            Assert.Equal(Visibility.Visible, diagnosticsList.Visibility);
            Assert.Equal(150d, diagnostics.ActualHeight, 1);

            editor.ToggleDefinitionPanelCommand.Execute(null);
            editor.ToggleDiagnosticsPanelCommand.Execute(null);
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            Assert.Equal(Visibility.Collapsed, definition.Visibility);
            Assert.Equal(Visibility.Visible, strip.Visibility);
            Assert.Equal(Visibility.Collapsed, diagnosticsList.Visibility);
            Assert.True(diagnostics.ActualHeight < 100d);

            editor.SelectedContentType = editor.ContentTypes.Single(item =>
                item.Registration.Identifier == "network.servers");
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            var inspector = Assert.IsType<Border>(view.FindName("GraphInspectorPanel"));
            Assert.Equal(Visibility.Collapsed, inspector.Visibility);
            Assert.Equal(Visibility.Visible, strip.Visibility);

            editor.ToggleDefinitionPanelCommand.Execute(null);
            editor.ToggleDiagnosticsPanelCommand.Execute(null);
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            Assert.Equal(Visibility.Visible, inspector.Visibility);
            Assert.Equal(Visibility.Collapsed, strip.Visibility);
            Assert.Equal(Visibility.Visible, diagnosticsList.Visibility);
            Assert.Equal("Editor.DiagnosticsPanelToggleLabel",
                BindingOperations.GetBinding(diagnosticsToggle, ContentControl.ContentProperty)?.Path.Path);
        });
    }

    [Fact]
    public void ContentEditorOverlay_Close_HidesOverlayAndRaisesDismissed()
    {
        StaTestRunner.Run(() =>
        {
            var host = CreateHost();
            var view = new ContentEditorOverlay { DataContext = host };
            var dismissed = false;
            view.Dismissed += (_, _) => dismissed = true;

            Assert.Equal(Visibility.Visible, view.Visibility);

            host.CloseCommand.Execute(null);

            Assert.Equal(Visibility.Collapsed, view.Visibility);
            Assert.True(dismissed);
        });
    }

    [Fact]
    public void DebugPanel_OpenContentEditorEntry_BindsToWindowCommand()
    {
        StaTestRunner.Run(() =>
        {
            var panel = new DebugPanel();
            var button = Assert.IsType<Button>(panel.FindName("OpenContentEditorButton"));
            var binding = Assert.IsType<Binding>(BindingOperations.GetBinding(button, Button.CommandProperty));
            Assert.Equal("DataContext.OpenContentEditorCommand", binding.Path.Path);
            Assert.Equal(RelativeSourceMode.FindAncestor, binding.RelativeSource.Mode);
            Assert.Equal(typeof(Window), binding.RelativeSource.AncestorType);
        });
    }
}

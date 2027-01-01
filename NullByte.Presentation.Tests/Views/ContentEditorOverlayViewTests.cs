using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.Shared.Controls;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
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
            Assert.Equal("Editor.Diagnostics", BindingOperations.GetBinding(
                Assert.IsType<ListBox>(view.FindName("DiagnosticsList")),
                ItemsControl.ItemsSourceProperty)?.Path.Path);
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
            Assert.Equal(original, host.Editor.Workspace.FindDocumentBySection("narrative")!.Serialize());
            editor.Text = original;
            Assert.True(host.Editor.JsonEditor.IsValid);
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

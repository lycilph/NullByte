using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.EventRules;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.Shared.Controls;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

[Collection("ContentEditorViews")]
public sealed class EventRuleEditorViewTests
{
    [Fact]
    public void ClassicThemes_IncludeSharedEditorScrollBarAndSelectionBrushes()
    {
        StaTestRunner.Run(() =>
        {
            var dark = ThemeTestHelper.LoadTheme(ThemeTestHelper.ClassicTheme);
            var light = ThemeTestHelper.LoadTheme(ThemeTestHelper.ClassicLightTheme);

            foreach (var theme in new[] { dark, light })
            {
                Assert.NotNull(theme["AccentHoverBrush"]);
                Assert.NotNull(theme["NavigationSelectedBrush"]);
                Assert.NotNull(theme["NavigationSelectedTextBrush"]);
                Assert.NotNull(theme["ScrollBarThumbBrush"]);
                Assert.NotNull(theme["ScrollBarThumbHoverBrush"]);
                Assert.NotNull(theme["ScrollBarThumbPressedBrush"]);
            }
        });
    }

    private static EventRuleEditorViewModel CreateEditor()
    {
        var workspace = new ContentEditorWorkspaceViewModel(
            ContentPackWorkspace.Load(ContentLoader.DefaultDirectory),
            ContentTypeCatalog.CreateDefault());
        workspace.SelectedContentType = workspace.ContentTypes.Single(item =>
            item.Registration.Identifier == "eventRules.rules");
        workspace.SelectedDefinition = workspace.OverviewItems.Single(item =>
            item.Identity == "rules.evaluate-faction-invitations");
        return Assert.IsType<EventRuleEditorViewModel>(workspace.EventRuleEditor);
    }

    [Fact]
    public void EventRuleEditorView_BindsStructuredControlsAndRendersAtEditorWidth()
    {
        StaTestRunner.Run(() =>
        {
            var editor = CreateEditor();
            var view = new EventRuleEditorView { DataContext = editor }.WithTheme();
            var host = new Grid { Width = 420, Height = 760 };
            host.Children.Add(view);
            host.Measure(new Size(420, 760));
            host.Arrange(new Rect(0, 0, 420, 760));
            host.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            var id = Assert.IsType<TextBox>(view.FindName("RuleIdBox"));
            Assert.Equal("Id", BindingOperations.GetBinding(id, TextBox.TextProperty)?.Path.Path);
            Assert.Same(view.FindResource("EnhancedTextBoxStyle"), id.Style);
            var lifetime = Assert.IsType<ComboBox>(view.FindName("LifetimeBox"));
            Assert.Equal("LifetimeOptions", BindingOperations.GetBinding(lifetime, ItemsControl.ItemsSourceProperty)?.Path.Path);
            Assert.Same(view.FindResource("EnhancedComboBoxStyle"), lifetime.Style);
            Assert.NotNull(view.FindResource("ScrollBarThumbStyle"));
            Assert.NotNull(view.FindResource(typeof(ScrollBar)));
            var triggers = Assert.IsType<ItemsControl>(view.FindName("TriggersList"));
            Assert.Equal("Triggers", BindingOperations.GetBinding(triggers, ItemsControl.ItemsSourceProperty)?.Path.Path);
            var effects = Assert.IsType<ItemsControl>(view.FindName("EffectsList"));
            Assert.Equal("Effects", BindingOperations.GetBinding(effects, ItemsControl.ItemsSourceProperty)?.Path.Path);
            Assert.NotNull(view.FindName("HasRequirementsBox"));
            Assert.NotNull(view.FindName("AddTriggerButton"));
            Assert.NotNull(view.FindName("AddEffectButton"));
            Assert.NotNull(view.FindName("MoveRuleUpButton"));
            Assert.NotNull(view.FindName("MoveRuleDownButton"));
            Assert.True(view.ActualWidth > 0d);
            Assert.True(view.ActualHeight > 0d);
        });
    }
}

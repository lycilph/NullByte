using MahApps.Metro.IconPacks;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media.Animation;
using NullByte.Presentation.Interfaces.Enhanced.Views.Editor;

namespace NullByte.Presentation.Tests.Views;

public sealed class EditorWorkspaceViewTests
{
    [Fact]
    public void Layout_EditorHeaderPanels_OccupyTheMainContentRow()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EditorWorkspaceView();

            var left = Assert.IsType<Border>(view.FindName("LeftPanel"));
            var center = Assert.IsType<Border>(view.FindName("CenterPanel"));
            var right = Assert.IsType<Border>(view.FindName("RightPanel"));
            var bottom = Assert.IsType<Border>(view.FindName("BottomPanel"));
            var editor = Assert.IsType<ICSharpCode.AvalonEdit.TextEditor>(view.FindName("Editor"));

            Assert.Equal(0, Grid.GetRow(left));
            Assert.Equal(3, Grid.GetRowSpan(left));
            Assert.Equal(0, Grid.GetColumn(left));
            Assert.Equal(0, Grid.GetRow(center));
            Assert.Equal(2, Grid.GetColumn(center));
            Assert.Equal(0, Grid.GetRow(right));
            Assert.Equal(4, Grid.GetColumn(right));
            Assert.Equal(2, Grid.GetRow(bottom));
            Assert.Equal(2, Grid.GetColumn(bottom));
            Assert.Equal(3, Grid.GetColumnSpan(bottom));
            Assert.True(center.IsAncestorOf(editor));
        });
    }

    [Fact]
    public void EditorPageHeader_UsesSharedHeaderBinding()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EditorWorkspaceView();
            var header = Assert.IsType<NullByte.Presentation.Interfaces.Enhanced.Controls.PageHeaderView>(
                view.FindName("EditorPageHeader"));

            Assert.Equal(
                "Header",
                BindingOperations.GetBinding(
                    header,
                    NullByte.Presentation.Interfaces.Enhanced.Controls.PageHeaderView.HeaderProperty)?.Path.Path);
        });
    }

    [Fact]
    public void ToolTipStyle_IsLegacyDarkBoxWithThinBorderAndCompactPadding()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EditorWorkspaceView();
            var style = Assert.IsType<Style>(view.FindResource(typeof(ToolTip)));
            var setters = style.Setters.OfType<Setter>().ToDictionary(setter => setter.Property);

            Assert.Equal(new Thickness(1), setters[Control.BorderThicknessProperty].Value);
            Assert.Equal(new Thickness(6, 3, 6, 3), setters[Control.PaddingProperty].Value);
            Assert.Equal(false, setters[ToolTip.HasDropShadowProperty].Value);
            Assert.NotNull(setters[Control.TemplateProperty].Value);
        });
    }

    [Fact]
    public void LanguageInfoPopup_AnchorsHoverAndSignatureHelpBesideEditorText()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EditorWorkspaceView();
            var popup = Assert.IsType<Popup>(view.FindName("LanguageInfoPopup"));
            var border = Assert.IsType<Border>(view.FindName("LanguageInfoBorder"));
            var text = Assert.IsType<TextBlock>(view.FindName("LanguageInfoText"));

            Assert.Equal(PlacementMode.RelativePoint, popup.Placement);
            Assert.True(popup.StaysOpen);
            Assert.False(popup.IsHitTestVisible);
            Assert.Null(view.FindName("SignaturePanel"));
            Assert.Equal(new Thickness(1), border.BorderThickness);
            Assert.Equal(new Thickness(6, 3, 6, 3), border.Padding);
            Assert.Equal(TextWrapping.Wrap, text.TextWrapping);
        });
    }

    [Fact]
    public void ScriptMemorySpinner_AnimatesWhileActiveDocumentIsMeasuring()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EditorWorkspaceView();
            var spinner = Assert.IsType<PackIconLucide>(view.FindName("ScriptMemorySpinner"));
            var style = Assert.IsType<Style>(view.FindResource("ScriptMemorySpinnerStyle"));
            var trigger = Assert.Single(style.Triggers.OfType<DataTrigger>());
            var binding = Assert.IsType<Binding>(trigger.Binding);

            Assert.Same(style, spinner.Style);
            Assert.Equal("True", trigger.Value?.ToString());
            Assert.Equal("ActiveDocument.IsMeasuring", binding.Path.Path);
            Assert.Equal(
                Visibility.Collapsed,
                style.Setters.OfType<Setter>()
                    .Single(setter => setter.Property == UIElement.VisibilityProperty)
                    .Value);
            Assert.Contains(trigger.EnterActions.Cast<TriggerAction>(), action => action is BeginStoryboard);
            Assert.Contains(trigger.ExitActions.Cast<TriggerAction>(), action => action is StopStoryboard);
        });
    }

    [Fact]
    public void QuickActionStyle_Buttons_LeftAlignTheirContent()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EditorWorkspaceView();
            var style = Assert.IsType<Style>(view.FindResource("EditorActionButton"));

            Assert.Contains(
                style.Setters.OfType<Setter>(),
                setter => setter.Property == Control.HorizontalContentAlignmentProperty &&
                          Equals(setter.Value, HorizontalAlignment.Left));
        });
    }
}

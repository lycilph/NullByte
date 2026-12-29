using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Views.Editor;
using System.Windows;
using System.Windows.Controls;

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

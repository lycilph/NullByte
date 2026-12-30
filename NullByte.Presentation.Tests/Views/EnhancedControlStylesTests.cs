using NullByte.Presentation.Interfaces.Enhanced.Views;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

public sealed class EnhancedControlStylesTests
{
    private static (Border Host, ResourceDictionary Styles) CreateHost()
    {
        var theme = (ResourceDictionary)System.Windows.Application.LoadComponent(
            new Uri("/NullByte;component/Interfaces/Enhanced/Resources/EnhancedTheme.xaml", UriKind.Relative));
        var styles = (ResourceDictionary)System.Windows.Application.LoadComponent(
            new Uri("/NullByte;component/Interfaces/Enhanced/Resources/EnhancedStyles.xaml", UriKind.Relative));
        var host = new Border();
        host.Resources.MergedDictionaries.Add(theme);
        host.Resources.MergedDictionaries.Add(styles);
        return (host, styles);
    }

    private static void Layout(FrameworkElement element)
    {
        element.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    }

    [Fact]
    public void ScrollBar_ImplicitStyle_UsesThemeThumbColours()
    {
        StaTestRunner.Run(() =>
        {
            var (host, _) = CreateHost();
            var scrollBar = new ScrollBar { Orientation = Orientation.Vertical };
            host.Width = 10;
            host.Height = 200;
            host.Child = scrollBar;
            scrollBar.ApplyTemplate();
            host.Measure(new Size(10, 200));
            host.Arrange(new Rect(0, 0, 10, 200));
            Layout(host);

            Assert.NotNull(scrollBar.Template);
            var track = Assert.IsType<Track>(scrollBar.Template.FindName("PART_Track", scrollBar));
            var thumb = track.Thumb;
            Assert.NotNull(thumb);
            thumb.ApplyTemplate();
            var visual = Assert.IsType<Border>(thumb.Template.FindName("ThumbVisual", thumb));
            Assert.Equal(
                Color.FromRgb(0x31, 0x50, 0x40),
                Assert.IsType<SolidColorBrush>(visual.Background).Color);
            Assert.Equal(10d, scrollBar.ActualWidth, 1);
        });
    }

    [Fact]
    public void EnhancedComboBoxStyle_ClosedAndDropdownChromeUseThemeBrushes()
    {
        StaTestRunner.Run(() =>
        {
            var (host, styles) = CreateHost();
            var combo = new ComboBox
            {
                Style = (Style)host.FindResource("EnhancedComboBoxStyle"),
                ItemsSource = new[] { 8, 16, 32 },
                SelectedItem = 16
            };
            host.Width = 120;
            host.Height = 40;
            host.Child = combo;
            combo.ApplyTemplate();
            host.Measure(new Size(120, 40));
            host.Arrange(new Rect(0, 0, 120, 40));
            Layout(host);

            Assert.Same(styles["EnhancedComboBoxItemStyle"], combo.ItemContainerStyle);
            var toggle = Assert.IsType<ToggleButton>(combo.Template.FindName("DropDownToggle", combo));
            toggle.ApplyTemplate();
            var toggleBorder = Assert.IsType<Border>(toggle.Template.FindName("ToggleBorder", toggle));
            Assert.Equal(
                Color.FromRgb(0x0D, 0x12, 0x10),
                Assert.IsType<SolidColorBrush>(toggleBorder.Background).Color);
            Assert.Equal(
                Color.FromRgb(0x29, 0x3B, 0x30),
                Assert.IsType<SolidColorBrush>(toggleBorder.BorderBrush).Color);

            var popup = Assert.IsType<Popup>(combo.Template.FindName("PART_Popup", combo));
            var dropDown = Assert.IsType<Border>(popup.Child);
            Assert.IsType<ScrollViewer>(dropDown.Child);
            Assert.Equal(16, combo.SelectedItem);
        });
    }

    [Fact]
    public void EnhancedCloudServersView_UsesStyledRamTierComboBox()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EnhancedCloudServersView();
            var combo = Assert.IsType<ComboBox>(view.FindName("RamTierComboBox"));
            Assert.Same(view.FindResource("EnhancedComboBoxStyle"), combo.Style);
            Assert.Equal("RAM tier", AutomationProperties.GetName(combo));
        });
    }
}

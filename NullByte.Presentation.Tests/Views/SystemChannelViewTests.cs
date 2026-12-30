using NullByte.Presentation.Interfaces.Enhanced.Views;
using NullByte.Presentation.Startup;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NullByte.Presentation.Tests.Views;

public sealed class SystemChannelViewTests
{
    [Fact]
    public void BackgroundRain_IsMutedAndBehindPageContent()
    {
        StaTestRunner.Run(() =>
        {
            var view = new SystemChannelView();
            view.Resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Application.LoadComponent(
                new Uri("/NullByte;component/Interfaces/Enhanced/Resources/EnhancedTheme.xaml", UriKind.Relative)));

            var rain = Assert.IsType<MatrixRainElement>(view.FindName("Rain"));
            var header = Assert.IsType<Border>(view.FindName("HeaderBar"));
            var root = Assert.IsType<Grid>(view.Content);

            Assert.Same(rain, root.Children[0]);
            Assert.Equal(2, Grid.GetRowSpan(rain));
            Assert.Equal(0.15d, rain.Opacity, 3);
            Assert.False(rain.IsHitTestVisible);
            Assert.Equal(Color.FromRgb(0x00, 0xFF, 0x5E), rain.RainColor);
            Assert.Equal(0x0D, ((SolidColorBrush)header.Background).Color.R);
            Assert.Equal(0xFF, ((SolidColorBrush)header.Background).Color.A);
        });
    }
}

using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Media;

namespace NullByte.Presentation.Tests.Views;

public sealed class ShellWindowChromeTests
{
    [Theory]
    [InlineData("/NullByte;component/Interfaces/Classic/Resources/ClassicTheme.xaml", "79C0FF", "21262D", "8B949E")]
    [InlineData("/NullByte;component/Interfaces/Enhanced/Resources/EnhancedTheme.xaml", "4ADE80", "223B30", "91A99A")]
    public void ThemeDictionary_ContainsMahAppsCaptionBrushes(
        string source,
        string accentColor,
        string hoverColor,
        string disabledColor)
    {
        StaTestRunner.Run(() =>
        {
            var theme = Assert.IsType<ResourceDictionary>(
                System.Windows.Application.LoadComponent(new Uri(source, UriKind.Relative)));

            Assert.Equal(ParseColor(accentColor), GetBrushColor(theme, "MahApps.Brushes.AccentBase"));
            Assert.Equal(ParseColor(hoverColor), GetBrushColor(theme, "MahApps.Brushes.WindowButtonCommands.Background.MouseOver"));
            Assert.Equal(ParseColor("07110B"), GetBrushColor(theme, "MahApps.Brushes.IdealForeground"));
            Assert.Equal(ParseColor(disabledColor), GetBrushColor(theme, "MahApps.Brushes.IdealForegroundDisabled"));
        });
    }

    private static Color ParseColor(string hex) =>
        Color.FromRgb(
            Convert.ToByte(hex[..2], 16),
            Convert.ToByte(hex[2..4], 16),
            Convert.ToByte(hex[4..6], 16));

    private static Color GetBrushColor(ResourceDictionary resources, string key) =>
        Assert.IsType<SolidColorBrush>(resources[key]).Color;
}

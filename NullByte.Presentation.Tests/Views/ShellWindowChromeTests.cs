using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Media;

namespace NullByte.Presentation.Tests.Views;

public sealed class ShellWindowChromeTests
{
    [Theory]
    [InlineData(ThemeTestHelper.ClassicTheme, "79C0FF", "21262D", "07110B", "8B949E")]
    [InlineData(ThemeTestHelper.ClassicLightTheme, "0969DA", "E7F0FB", "FFFFFF", "607568")]
    [InlineData(ThemeTestHelper.EnhancedTheme, "4ADE80", "223B30", "07110B", "91A99A")]
    [InlineData(ThemeTestHelper.EnhancedLightTheme, "168A45", "E5F0E8", "FFFFFF", "607568")]
    public void ThemeDictionary_ContainsMahAppsCaptionBrushes(
        string source,
        string accentColor,
        string hoverColor,
        string idealForeground,
        string disabledColor)
    {
        StaTestRunner.Run(() =>
        {
            var theme = ThemeTestHelper.LoadTheme(source);

            Assert.Equal(ParseColor(accentColor), GetBrushColor(theme, "MahApps.Brushes.AccentBase"));
            Assert.Equal(ParseColor(hoverColor), GetBrushColor(theme, "MahApps.Brushes.WindowButtonCommands.Background.MouseOver"));
            Assert.Equal(ParseColor(idealForeground), GetBrushColor(theme, "MahApps.Brushes.IdealForeground"));
            Assert.Equal(ParseColor(disabledColor), GetBrushColor(theme, "MahApps.Brushes.IdealForegroundDisabled"));
        });
    }

    [Theory]
    [InlineData(ThemeTestHelper.ClassicTheme, ThemeTestHelper.ClassicLightTheme)]
    [InlineData(ThemeTestHelper.EnhancedTheme, ThemeTestHelper.EnhancedLightTheme)]
    public void ThemeDictionary_DarkAndLightContainTheSameKeys(string darkSource, string lightSource)
    {
        StaTestRunner.Run(() =>
        {
            var dark = ThemeTestHelper.LoadTheme(darkSource);
            var light = ThemeTestHelper.LoadTheme(lightSource);

            Assert.Equal(
                dark.Keys.Cast<object>().Select(key => key.ToString()).Order(StringComparer.Ordinal),
                light.Keys.Cast<object>().Select(key => key.ToString()).Order(StringComparer.Ordinal));
        });
    }

    [Fact]
    public void LightThemes_UseOldLightPalette()
    {
        StaTestRunner.Run(() =>
        {
            var enhanced = ThemeTestHelper.LoadTheme(ThemeTestHelper.EnhancedLightTheme);
            var classic = ThemeTestHelper.LoadTheme(ThemeTestHelper.ClassicLightTheme);

            Assert.Equal(ParseColor("F3F7F4"), GetBrushColor(enhanced, "WindowBackgroundBrush"));
            Assert.Equal(ParseColor("FFFFFF"), GetBrushColor(enhanced, "PanelBackgroundBrush"));
            Assert.Equal(ParseColor("17251C"), GetBrushColor(enhanced, "PrimaryTextBrush"));
            Assert.Equal(ParseColor("607568"), GetBrushColor(enhanced, "SecondaryTextBrush"));
            Assert.Equal(ParseColor("168A45"), GetBrushColor(enhanced, "AccentBrush"));
            Assert.Equal(ParseColor("F3F7F4"), GetBrushColor(classic, "WindowBackgroundBrush"));
            Assert.Equal(ParseColor("FFFFFF"), GetBrushColor(classic, "PanelBackgroundBrush"));
            Assert.Equal(ParseColor("17251C"), GetBrushColor(classic, "PrimaryTextBrush"));
            Assert.Equal(ParseColor("0969DA"), GetBrushColor(classic, "AccentBrush"));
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

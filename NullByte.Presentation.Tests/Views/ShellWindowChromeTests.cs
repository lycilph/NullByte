using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Media;

namespace NullByte.Presentation.Tests.Views;

public sealed class ShellWindowChromeTests
{
    [Theory]
    [InlineData("/NullByte;component/Resources/ClassicTheme.xaml", "79C0FF", "21262D", "8B949E")]
    [InlineData("/NullByte;component/Resources/EnhancedTheme.xaml", "4ADE80", "223B30", "91A99A")]
    public void ThemeDictionary_ContainsMahAppsCaptionBrushes(
        string source,
        string accentColor,
        string hoverColor,
        string disabledColor)
    {
        RunOnSta(() =>
        {
            var theme = Assert.IsType<ResourceDictionary>(
                Application.LoadComponent(new Uri(source, UriKind.Relative)));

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

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
            ExceptionDispatchInfo.Capture(failure).Throw();
    }
}

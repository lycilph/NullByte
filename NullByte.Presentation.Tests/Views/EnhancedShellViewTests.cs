using MahApps.Metro.IconPacks;
using NullByte.Presentation.Views;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

public sealed class EnhancedShellViewTests
{
    [Fact]
    public void LeftTabButtonStyle_WhenSelected_ShowsAccentBarAndSelectedStyling()
    {
        RunOnSta(() =>
        {
            var view = new EnhancedShellView();
            var icon = new PackIconLucide
            {
                Style = (Style)view.FindResource("LeftTabIconStyle")
            };
            var button = new NavigationTabButton
            {
                Style = (Style)view.FindResource("LeftTabButtonStyle"),
                IsSelected = true,
                Content = icon
            };
            if (view.Content is Grid host)
                host.Children.Add(button);

            button.ApplyTemplate();
            button.Measure(new Size(200, 42));
            button.Arrange(new Rect(0, 0, 200, 42));
            button.UpdateLayout();
            FlushDispatcher();

            var root = (Grid)VisualTreeHelper.GetChild(button, 0);
            var bar = (Border)button.Template.FindName("SelectionBar", button);

            Assert.Equal(Visibility.Visible, bar.Visibility);
            Assert.IsType<LinearGradientBrush>(root.Background);
            Assert.Equal(FontWeights.Bold, button.FontWeight);
            Assert.Equal(Color.FromRgb(0xF2, 0xF8, 0xF4), Assert.IsType<SolidColorBrush>(button.Foreground).Color);
            Assert.Equal(Color.FromRgb(0x4A, 0xDE, 0x80), Assert.IsType<SolidColorBrush>(icon.Foreground).Color);
            Assert.Null(button.Template.FindName("FocusRing", button));

            button.IsSelected = false;
            FlushDispatcher();

            Assert.Equal(Visibility.Collapsed, bar.Visibility);
            Assert.Equal(FontWeights.Normal, button.FontWeight);
            Assert.Equal(Color.FromRgb(0x91, 0xA9, 0x9A), Assert.IsType<SolidColorBrush>(button.Foreground).Color);
            Assert.Equal(Color.FromRgb(0x91, 0xA9, 0x9A), Assert.IsType<SolidColorBrush>(icon.Foreground).Color);
        });
    }

    [Fact]
    public void EnhancedTextBoxStyle_WhenApplied_UsesGreenSelectionBrush()
    {
        RunOnSta(() =>
        {
            var theme = (ResourceDictionary)Application.LoadComponent(
                new Uri("/NullByte;component/Resources/EnhancedTheme.xaml", UriKind.Relative));
            var styles = (ResourceDictionary)Application.LoadComponent(
                new Uri("/NullByte;component/Resources/EnhancedStyles.xaml", UriKind.Relative));
            var host = new Border();
            host.Resources.MergedDictionaries.Add(theme);
            host.Resources.MergedDictionaries.Add(styles);
            var input = new TextBox
            {
                Style = (Style)host.FindResource("EnhancedTextBoxStyle")
            };
            host.Child = input;
            input.ApplyTemplate();
            input.Measure(new Size(200, 30));
            input.Arrange(new Rect(0, 0, 200, 30));
            input.UpdateLayout();
            FlushDispatcher();

            var selection = Assert.IsType<SolidColorBrush>(input.SelectionBrush);
            var caret = Assert.IsType<SolidColorBrush>(input.CaretBrush);

            Assert.Equal(Color.FromRgb(0x4A, 0xDE, 0x80), selection.Color);
            Assert.Equal(Color.FromRgb(0xE3, 0xEE, 0xE6), caret.Color);
        });
    }

    private static void FlushDispatcher() =>
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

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

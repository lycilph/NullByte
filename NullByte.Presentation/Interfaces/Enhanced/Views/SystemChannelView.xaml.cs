using System.Windows;
using System.Windows.Controls;

namespace NullByte.Presentation.Interfaces.Enhanced.Views;

public partial class SystemChannelView : UserControl
{
    private bool isRainActive;

    public SystemChannelView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += OnIsVisibleChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => UpdateRain();

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        isRainActive = false;
        Rain.Stop();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) => UpdateRain();

    private void UpdateRain()
    {
        if (IsLoaded && IsVisible)
        {
            if (isRainActive)
                return;

            isRainActive = true;
            _ = StartRainWhenWarmAsync();
            return;
        }

        isRainActive = false;
        Rain.Stop();
    }

    private async Task StartRainWhenWarmAsync()
    {
        await Rain.WarmUpAsync();
        if (!isRainActive || !IsLoaded || !IsVisible)
            return;

        Rain.Start();
    }
}

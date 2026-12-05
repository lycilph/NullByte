using NullByte.ViewModels.Workspace;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace NullByte.Views.Workspace;

public partial class StatsView : UserControl
{
    private readonly DispatcherTimer refreshTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(250)
    };

    private bool isRefreshing;

    public StatsView()
    {
        InitializeComponent();

        refreshTimer.Tick += OnRefreshTimerTick;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        refreshTimer.Start();
        await RefreshAsync();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        refreshTimer.Stop();
    }

    private async void OnRefreshTimerTick(object? sender, EventArgs e)
    {
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (isRefreshing || DataContext is not StatsViewModel viewModel)
            return;

        isRefreshing = true;

        try
        {
            await viewModel.LoadAsync();
        }
        finally
        {
            isRefreshing = false;
        }
    }
}

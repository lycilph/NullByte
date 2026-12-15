using NullByte.ViewModels.Workspace;
using System.Windows;
using System.Windows.Controls;

namespace NullByte.Views.Workspace;

public partial class NetworkMapPageView : UserControl
{
    public NetworkMapPageView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is NetworkMapPageViewModel viewModel)
            viewModel.Activate();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is NetworkMapPageViewModel viewModel)
            viewModel.Deactivate();
    }
}

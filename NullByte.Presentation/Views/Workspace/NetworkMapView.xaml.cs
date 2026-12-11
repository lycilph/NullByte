using System.Windows;
using System.Windows.Controls;
using NullByte.ViewModels.Workspace;

namespace NullByte.Views.Workspace;

public partial class NetworkMapView : UserControl
{
    public NetworkMapView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is NetworkMapViewModel viewModel)
            viewModel.Activate();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is NetworkMapViewModel viewModel)
            viewModel.Deactivate();
    }
}

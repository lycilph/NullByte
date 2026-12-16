using NullByte.ViewModels.Workspace;
using System.Windows.Controls;

namespace NullByte.Views.Workspace;

public partial class CloudServersPageView : UserControl
{
    public CloudServersPageView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is CloudServersPageViewModel viewModel)
            viewModel.Activate();
    }

    private void OnUnloaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is CloudServersPageViewModel viewModel)
            viewModel.Deactivate();
    }
}

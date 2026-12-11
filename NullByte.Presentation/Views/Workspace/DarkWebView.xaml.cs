using System.Windows;
using System.Windows.Controls;
using NullByte.ViewModels.Workspace;

namespace NullByte.Views.Workspace;

public partial class DarkWebView : UserControl
{
    public DarkWebView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is DarkWebViewModel viewModel)
            viewModel.Activate();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is DarkWebViewModel viewModel)
            viewModel.Deactivate();
    }
}

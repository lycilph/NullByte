using System.Windows.Controls;
using NullByte.ViewModels.Workspace;

namespace NullByte.Views.Workspace;

public partial class BotnetView : UserControl
{
    public BotnetView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is BotnetViewModel viewModel)
            viewModel.Activate();
    }

    private void OnUnloaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is BotnetViewModel viewModel)
            viewModel.Deactivate();
    }
}
using System.Windows;
using System.Windows.Controls;
using NullByte.ViewModels.Workspace;

namespace NullByte.Views.Workspace;

public partial class StatsView : UserControl
{
    public StatsView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is StatsViewModel viewModel)
            await viewModel.LoadAsync();
    }
}

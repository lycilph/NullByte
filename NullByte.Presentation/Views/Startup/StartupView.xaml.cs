using System.Windows;
using System.Windows.Controls;
using NullByte.Presentation.Views.Startup;
using NullByte.ViewModels.Startup;

namespace NullByte.Views.Startup;

public partial class StartupView : UserControl
{
    private bool hasStarted;

    public StartupView()
    {
        InitializeComponent();
        RootGrid.Children.Insert(0, new MatrixRainSurface());
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (hasStarted || DataContext is not StartupViewModel viewModel)
            return;

        hasStarted = true;
        await viewModel.RunAsync();
    }
}

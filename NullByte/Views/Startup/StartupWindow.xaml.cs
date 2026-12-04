using System.Windows;

namespace NullByte.Views.Startup;

public partial class StartupWindow : Window
{
    public StartupWindow()
    {
        InitializeComponent();
        RootGrid.Children.Insert(0, new MatrixRainSurface());
    }
}

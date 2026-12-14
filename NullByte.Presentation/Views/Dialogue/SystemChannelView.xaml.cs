using System.Windows.Controls;
using NullByte.Presentation.Views.Startup;

namespace NullByte.Views.Dialogue;

public partial class SystemChannelView : UserControl
{
    public SystemChannelView()
    {
        InitializeComponent();

        var matrixRain = new MatrixRainSurface { Opacity = 0.12 };
        Grid.SetRowSpan(matrixRain, 3);
        RootGrid.Children.Insert(0, matrixRain);
    }
}

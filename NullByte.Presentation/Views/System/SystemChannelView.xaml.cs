using NullByte.Presentation.Views.Startup;
using System.Windows.Controls;

namespace NullByte.Views.Dialogue;

public partial class SystemChannelView : UserControl
{
    public SystemChannelView()
    {
        InitializeComponent();
        RootGrid.Children.Insert(0, new MatrixRainSurface { Opacity = 0.12 });
    }
}

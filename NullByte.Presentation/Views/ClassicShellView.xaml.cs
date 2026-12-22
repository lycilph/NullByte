using System.Windows.Controls;

namespace NullByte.Presentation.Views;

public partial class BlueShellView : UserControl
{
    public BlueShellView()
    {
        InitializeComponent();
    }

    public void FocusActiveSurface() => Surface.FocusActiveSurface();
}

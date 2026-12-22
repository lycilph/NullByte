using System.Windows.Controls;

namespace NullByte.Presentation.Views;

public partial class ClassicShellView : UserControl
{
    public ClassicShellView()
    {
        InitializeComponent();
    }

    public void FocusActiveSurface() => Surface.FocusActiveSurface();
}

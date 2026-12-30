using System.Windows.Controls;
using NullByte.Presentation.Shared.Controls;

namespace NullByte.Presentation.Interfaces.Classic.Views;

public partial class ClassicShellView : UserControl, IFocusableShell
{
    public ClassicShellView()
    {
        InitializeComponent();
    }

    public void FocusActiveSurface() => Surface.FocusActiveSurface();
}

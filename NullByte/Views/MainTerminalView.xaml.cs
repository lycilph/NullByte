using System.Windows.Controls;

namespace NullByte.Views;

public partial class MainTerminalView : UserControl
{
    public MainTerminalView()
    {
        InitializeComponent();
        Loaded += (_, _) => CommandInput.Focus();
    }
}

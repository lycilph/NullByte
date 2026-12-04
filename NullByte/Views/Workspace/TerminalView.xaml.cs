using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.Views.Workspace;

public partial class TerminalView : UserControl
{
    public TerminalView()
    {
        InitializeComponent();
        Loaded += (_, _) => Keyboard.Focus(CommandInput);
    }
}

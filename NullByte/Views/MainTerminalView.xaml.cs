using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.Views;

public partial class MainTerminalView : UserControl
{
    public MainTerminalView()
    {
        InitializeComponent();
        Loaded += (_, _) => Keyboard.Focus(CommandInput);
    }
}

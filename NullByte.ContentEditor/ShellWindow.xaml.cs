using MahApps.Metro.Controls;
using NullByte.ContentEditor.ViewModels.Shell;

namespace NullByte.ContentEditor;

/// <summary>Hosts persistent editor chrome and the selected feature view.</summary>
public partial class ShellWindow : MetroWindow
{
    public ShellWindow(ShellViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        InitializeComponent();
        DataContext = viewModel;
    }
}

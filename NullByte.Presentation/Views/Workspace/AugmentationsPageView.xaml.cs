using NullByte.ViewModels.Workspace;
using System.Windows.Controls;

namespace NullByte.Views.Workspace;

public partial class AugmentationsPageView : UserControl
{
    public AugmentationsPageView()
    {
        InitializeComponent();
        Loaded += (_, _) => (DataContext as ActivityPageViewModelBase)?.Activate();
        Unloaded += (_, _) => (DataContext as ActivityPageViewModelBase)?.Deactivate();
    }
}

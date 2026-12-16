using NullByte.ViewModels.Workspace;
using NullByte.ViewModels.Workspace.Activities;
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

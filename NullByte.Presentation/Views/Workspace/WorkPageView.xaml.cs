using NullByte.ViewModels.Workspace;
using System.Windows.Controls;

namespace NullByte.Views.Workspace;

public partial class WorkPageView : UserControl
{
    public WorkPageView()
    {
        InitializeComponent();
        Loaded += (_, _) => (DataContext as ActivityPageViewModelBase)?.Activate();
        Unloaded += (_, _) => (DataContext as ActivityPageViewModelBase)?.Deactivate();
    }
}

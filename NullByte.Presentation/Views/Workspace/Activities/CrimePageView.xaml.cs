using NullByte.ViewModels.Workspace;
using NullByte.ViewModels.Workspace.Activities;
using System.Windows.Controls;

namespace NullByte.Views.Workspace.Activities;

public partial class CrimePageView : UserControl
{
    public CrimePageView()
    {
        InitializeComponent();
        Loaded += (_, _) => (DataContext as ActivityPageViewModelBase)?.Activate();
        Unloaded += (_, _) => (DataContext as ActivityPageViewModelBase)?.Deactivate();
    }
}

using NullByte.ViewModels.Editor;
using System.Windows;
using System.Windows.Controls;

namespace NullByte.Views.Editor;

/// <summary>Explorer tree surface; selection is view behaviour forwarded to the view model.</summary>
public partial class ExplorerView : UserControl
{
    public ExplorerView()
    {
        InitializeComponent();
    }

    private void OnSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (DataContext is ExplorerViewModel viewModel)
            viewModel.SelectNode(e.NewValue as ExplorerNodeViewModel);
    }
}

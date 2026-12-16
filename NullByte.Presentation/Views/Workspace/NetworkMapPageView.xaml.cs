using NullByte.ViewModels.Workspace;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace NullByte.Views.Workspace;

public partial class NetworkMapPageView : UserControl
{
    public NetworkMapPageView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is NetworkMapPageViewModel viewModel)
        {
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            viewModel.Activate();
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is NetworkMapPageViewModel viewModel)
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            viewModel.Deactivate();
        }
    }

    // G/L view switching, Ctrl+F search focus and '/' refocus. View-level
    // shortcuts only; they never fire while the user is typing.
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not NetworkMapPageViewModel viewModel) return;

        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            FocusSearch();
            e.Handled = true;
            return;
        }

        if (Keyboard.FocusedElement is TextBox or ComboBox) return;

        switch (e.Key)
        {
            case Key.G:
                viewModel.ShowGraphCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.L:
                viewModel.ShowListCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.OemQuestion:
                if (viewModel.IsListView)
                {
                    FocusSearch();
                    e.Handled = true;
                }
                break;
        }
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not NetworkMapPageViewModel viewModel) return;

        if (e.Key == Key.Escape)
        {
            viewModel.SearchText = string.Empty;
            ServerList.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && viewModel.IsListView)
        {
            if (viewModel.SelectedServer is null && viewModel.VisibleServers.Count > 0)
                viewModel.SelectServerCommand.Execute(viewModel.VisibleServers[0]);
            ServerList.Focus();
            e.Handled = true;
        }
    }

    private void OnServerListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not NetworkMapPageViewModel viewModel) return;
        if (e.AddedItems.Count != 1 || e.AddedItems[0] is not NetworkMapNodeViewModel node) return;
        if (viewModel.SelectedServer?.Id == node.Id) return;
        viewModel.SelectServerCommand.Execute(node);
    }

    private void OnServerListKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not NetworkMapPageViewModel viewModel) return;
        if (e.Key != Key.Enter) return;
        if (!viewModel.CanConnect) return;
        viewModel.ConnectToSelectedCommand.Execute(null);
        e.Handled = true;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DataContext is not NetworkMapPageViewModel viewModel) return;

        if (e.PropertyName == nameof(NetworkMapPageViewModel.IsListView) && viewModel.IsListView)
        {
            // Defer until the list surface becomes visible.
            Dispatcher.BeginInvoke(DispatcherPriority.Background, FocusSearch);
        }
        else if (e.PropertyName == nameof(NetworkMapPageViewModel.SelectedServer)
            && viewModel.IsListView
            && viewModel.SelectedServer is not null
            && viewModel.VisibleServers.Contains(viewModel.SelectedServer))
        {
            var selected = viewModel.SelectedServer;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () => ServerList.ScrollIntoView(selected));
        }
    }

    private void FocusSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }
}

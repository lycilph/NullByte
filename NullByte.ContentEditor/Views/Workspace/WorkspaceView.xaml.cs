using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace NullByte.ContentEditor.Views.Workspace;

public partial class WorkspaceView : UserControl
{
    private INotifyPropertyChanged? observedViewModel;

    public WorkspaceView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (observedViewModel is not null)
            observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;

        observedViewModel = e.NewValue as INotifyPropertyChanged;
        if (observedViewModel is not null)
            observedViewModel.PropertyChanged += OnViewModelPropertyChanged;

        ConfigureCatalogColumns();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NullByte.ContentEditor.ViewModels.Workspace.WorkspaceViewModel.CurrentCatalog))
            ConfigureCatalogColumns();

        if (e.PropertyName == "SelectedProblemPath")
            Dispatcher.BeginInvoke(new Action(FocusProblemField), DispatcherPriority.Loaded);
    }

    private void ConfigureCatalogColumns()
    {
        if (DataContext is not NullByte.ContentEditor.ViewModels.Workspace.WorkspaceViewModel viewModel)
            return;

        CatalogGrid.Columns.Clear();
        var columns = viewModel.CurrentCatalog?.Columns;
        if (columns is null)
        {
            CatalogGrid.Columns.Add(new DataGridTextColumn { Header = "ID / HOSTNAME", Binding = new Binding(nameof(NullByte.ContentEditor.ViewModels.Workspace.CatalogRow.Id)), Width = new DataGridLength(1.5, DataGridLengthUnitType.Star) });
            CatalogGrid.Columns.Add(new DataGridTextColumn { Header = "PRIMARY", Binding = new Binding(nameof(NullByte.ContentEditor.ViewModels.Workspace.CatalogRow.Primary)), Width = new DataGridLength(1.1, DataGridLengthUnitType.Star) });
            CatalogGrid.Columns.Add(new DataGridTextColumn { Header = "SECONDARY", Binding = new Binding(nameof(NullByte.ContentEditor.ViewModels.Workspace.CatalogRow.Secondary)), Width = new DataGridLength(1.1, DataGridLengthUnitType.Star) });
            CatalogGrid.Columns.Add(new DataGridTextColumn { Header = "STATE", Binding = new Binding(nameof(NullByte.ContentEditor.ViewModels.Workspace.CatalogRow.State)), Width = DataGridLength.Auto });
            CatalogGrid.Columns.Add(new DataGridTextColumn { Header = "VALIDATION", Binding = new Binding(nameof(NullByte.ContentEditor.ViewModels.Workspace.CatalogRow.Validation)), Width = new DataGridLength(1.5, DataGridLengthUnitType.Star) });
            return;
        }

        foreach (var column in columns)
        {
            CatalogGrid.Columns.Add(new DataGridTextColumn
            {
                Header = column.Header,
                Binding = new Binding(column.BindingPath),
                Width = new DataGridLength(column.Width, DataGridLengthUnitType.Star)
            });
        }
    }

    private void FocusProblemField()
    {
        if (DataContext is not NullByte.ContentEditor.ViewModels.Workspace.WorkspaceViewModel viewModel)
            return;

        var field = viewModel.SelectedProblemPath.Split('.').LastOrDefault();
        if (field == "ports")
        {
            var portOption = FindVisualChild<CheckBox>(DetailPortsOptions);
            if (portOption is not null && portOption.IsVisible && portOption.IsEnabled)
                portOption.Focus();
            return;
        }

        Control? target = field switch
        {
            "hostname" => DetailHostnameField,
            "maximumMoney" => DetailMaximumMoneyField,
            "startingMoney" => DetailStartingMoneyField,
            "baseDifficulty" => DetailBaseDifficultyField,
            "minimumSecurity" => DetailMinimumSecurityField,
            "startingSecurity" => DetailStartingSecurityField,
            "requiredHackingLevel" => DetailRequiredHackingLevelField,
            "growthParameter" => DetailGrowthParameterField,
            "maximumRam" => DetailMaximumRamField,
            "requiredPorts" => DetailRequiredPortsField,
            "from" => DetailConnectionFromField,
            "to" => DetailConnectionToField,
            _ => null
        };

        if (target is null || !target.IsVisible || !target.IsEnabled)
            return;

        target.Focus();
        if (target is TextBox textBox)
            textBox.SelectAll();
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
                return match;

            var descendant = FindVisualChild<T>(child);
            if (descendant is not null)
                return descendant;
        }

        return null;
    }

    private void WorkspaceView_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.K)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Oem2 && !SearchBox.IsKeyboardFocusWithin)
        {
            SearchBox.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.IsKeyboardFocusWithin)
        {
            SearchBox.Clear();
            CatalogGrid.Focus();
            e.Handled = true;
        }
    }
}

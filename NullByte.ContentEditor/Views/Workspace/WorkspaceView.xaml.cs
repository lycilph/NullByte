using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == "SelectedProblemPath")
            Dispatcher.BeginInvoke(new Action(FocusProblemField), DispatcherPriority.Loaded);
    }

    private void FocusProblemField()
    {
        if (DataContext is not NullByte.ContentEditor.ViewModels.Workspace.WorkspaceViewModel viewModel)
            return;

        var field = viewModel.SelectedProblemPath.Split('.').LastOrDefault();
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
            "ports" => DetailPortsField,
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

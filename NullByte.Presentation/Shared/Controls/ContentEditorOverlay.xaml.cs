using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NullByte.Presentation.ContentEditor.Framework;

namespace NullByte.Presentation.Shared.Controls;

public partial class ContentEditorOverlay : UserControl
{
    private ContentEditorHostViewModel? viewModel;

    public ContentEditorOverlay()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    public event EventHandler? Dismissed;

    public void FocusEditor()
    {
        if (viewModel?.IsOpen != true || !IsLoaded)
            return;
        FocusSearchBox();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(DataContext as ContentEditorHostViewModel);
        ApplyState(raiseDismissed: false);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(null);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        AttachViewModel(e.NewValue as ContentEditorHostViewModel);
        ApplyState(raiseDismissed: false);
    }

    private void AttachViewModel(ContentEditorHostViewModel? next)
    {
        if (viewModel is not null)
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        viewModel = next;

        if (viewModel is not null)
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ContentEditorHostViewModel.IsOpen))
            return;

        if (Dispatcher.CheckAccess())
            ApplyState(raiseDismissed: true);
        else
            Dispatcher.BeginInvoke(() => ApplyState(raiseDismissed: true));
    }

    private void ApplyState(bool raiseDismissed)
    {
        var wasVisible = Visibility == Visibility.Visible;
        var isOpen = viewModel?.IsOpen == true;
        Visibility = isOpen ? Visibility.Visible : Visibility.Collapsed;

        if (isOpen)
        {
            if (IsLoaded)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                {
                    if (viewModel?.IsOpen == true)
                        FocusSearchBox();
                });
            }
            return;
        }

        if (wasVisible && raiseDismissed)
            Dismissed?.Invoke(this, EventArgs.Empty);
    }

    private void FocusSearchBox()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }
}

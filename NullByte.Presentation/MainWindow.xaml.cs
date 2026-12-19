using NullByte.Presentation.ViewModels;
using System.Collections.Specialized;
using System.Windows;

namespace NullByte.Presentation;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => InputBox.Focus();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is MainWindowViewModel oldViewModel)
            oldViewModel.Lines.CollectionChanged -= OnLinesChanged;
        if (e.NewValue is MainWindowViewModel newViewModel)
            newViewModel.Lines.CollectionChanged += OnLinesChanged;
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
            OutputScroll.ScrollToEnd();
    }
}

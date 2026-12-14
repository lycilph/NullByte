using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using NullByte.ViewModels.Dialogue;

namespace NullByte.Views.Dialogue;

public partial class SystemChannelView : UserControl
{
    private SystemChannelViewModel? observedViewModel;

    public SystemChannelView()
    {
        InitializeComponent();
    }

    private void OnViewLoaded(object sender, RoutedEventArgs e) =>
        Trace($"VIEW LOADED instance={Identity(this)}");

    private void OnViewUnloaded(object sender, RoutedEventArgs e) =>
        Trace($"VIEW UNLOADED instance={Identity(this)}");

    private void OnViewDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (observedViewModel is not null)
        {
            observedViewModel.Entries.CollectionChanged -= OnEntriesCollectionChanged;
            observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        observedViewModel = e.NewValue as SystemChannelViewModel;
        if (observedViewModel is not null)
        {
            observedViewModel.Entries.CollectionChanged += OnEntriesCollectionChanged;
            observedViewModel.PropertyChanged += OnViewModelPropertyChanged;
            Trace($"DATACONTEXT changed vm={Identity(observedViewModel)} entries={observedViewModel.Entries.Count}");
        }
        else
        {
            Trace($"DATACONTEXT changed to {e.NewValue?.GetType().FullName ?? "<null>"}");
        }
    }

    private void OnEntriesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        Trace($"ENTRIES action={e.Action} index={e.NewStartingIndex} oldIndex={e.OldStartingIndex} count={observedViewModel?.Entries.Count}");


    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemChannelViewModel.IsConversationVisible) &&
            sender is SystemChannelViewModel viewModel)
            Trace($"VIEWMODEL IsConversationVisible={viewModel.IsConversationVisible}");
    }

    private void OnTrackedContainerIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            var parent = element.Parent as FrameworkElement;
            Trace($"CONTAINER VISIBLE name={element.Name} type={element.GetType().Name} visible={e.NewValue} localVisibility={element.Visibility} parent={parent?.Name ?? parent?.GetType().Name ?? "<none>"} parentVisible={parent?.IsVisible}");
        }
    }

    private void OnTrackedButtonLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
            Trace($"BUTTON LOADED kind={element.Tag} id={Identity(element)} size={element.ActualWidth:0.##}x{element.ActualHeight:0.##}");
    }

    private void OnTrackedButtonUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
            Trace($"BUTTON UNLOADED kind={element.Tag} id={Identity(element)}");
    }

    private void OnTrackedButtonSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is FrameworkElement element)
            Trace($"BUTTON SIZE kind={element.Tag} id={Identity(element)} old={e.PreviousSize.Width:0.##}x{e.PreviousSize.Height:0.##} new={e.NewSize.Width:0.##}x{e.NewSize.Height:0.##}");
    }

    private void OnTrackedButtonIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is FrameworkElement element)
            Trace($"BUTTON VISIBLE kind={element.Tag} id={Identity(element)} visible={e.NewValue}");
    }

    private static string Identity(object value) =>
        RuntimeHelpers.GetHashCode(value).ToString("X");

    private static void Trace(string message) =>
        Debug.WriteLine($"[SYSTEM-DIAG {DateTime.Now:HH:mm:ss.fff}] {message}");
}

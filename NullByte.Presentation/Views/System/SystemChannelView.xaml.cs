using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using NullByte.Presentation.Views.Startup;
using NullByte.ViewModels.Dialogue;

namespace NullByte.Views.Dialogue;

public partial class SystemChannelView : UserControl
{
    private SystemChannelViewModel? observedViewModel;
    private bool isTrackingContainers;

    public SystemChannelView()
    {
        InitializeComponent();

        var matrixRain = new MatrixRainSurface { Opacity = 0.12 };
        Grid.SetRowSpan(matrixRain, 3);
        RootGrid.Children.Insert(0, matrixRain);
    }

    private void OnViewLoaded(object sender, RoutedEventArgs e)
    {
        Trace($"VIEW LOADED instance={Identity(this)}");
        if (isTrackingContainers)
            return;

        EntriesItemsControl.ItemContainerGenerator.StatusChanged += OnEntryContainersStatusChanged;
        isTrackingContainers = true;
        TraceEntrySnapshot("view-loaded");
    }

    private void OnViewUnloaded(object sender, RoutedEventArgs e)
    {
        Trace($"VIEW UNLOADED instance={Identity(this)}");
        if (!isTrackingContainers)
            return;

        EntriesItemsControl.ItemContainerGenerator.StatusChanged -= OnEntryContainersStatusChanged;
        isTrackingContainers = false;
    }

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
            TraceEntrySnapshot("data-context-changed");
        }
        else
        {
            Trace($"DATACONTEXT changed to {e.NewValue?.GetType().FullName ?? "<null>"}");
        }
    }

    private void OnEntriesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Trace($"ENTRIES action={e.Action} index={e.NewStartingIndex} oldIndex={e.OldStartingIndex} count={observedViewModel?.Entries.Count} new={FormatItems(e.NewItems)} old={FormatItems(e.OldItems)}");
        TraceEntrySnapshot("entries-collection-changed");
    }

    private void OnEntryContainersStatusChanged(object? sender, EventArgs e)
    {
        if (EntriesItemsControl.ItemContainerGenerator.Status == System.Windows.Controls.Primitives.GeneratorStatus.ContainersGenerated)
            TraceEntrySnapshot("containers-generated");
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemChannelViewModel.IsConversationVisible) &&
            sender is SystemChannelViewModel viewModel)
        {
            Trace($"VIEWMODEL IsConversationVisible={viewModel.IsConversationVisible}");
            TraceEntrySnapshot("conversation-visibility-changed");
        }
    }

    private void TraceEntrySnapshot(string reason)
    {
        var count = EntriesItemsControl.Items.Count;
        var containers = new List<string>(count);

        for (var index = 0; index < count; index++)
        {
            var item = EntriesItemsControl.Items[index];
            var container = EntriesItemsControl.ItemContainerGenerator.ContainerFromIndex(index);
            var button = FindEntryButton(container);
            containers.Add($"[{index}] item={Identity(item)} title={GetItemTitle(item)} container={Identity(container)} button={Identity(button)}");
        }

        Trace($"ENTRY SNAPSHOT reason={reason} items={count} generated={EntriesItemsControl.ItemContainerGenerator.Status} {string.Join(" | ", containers)}");
    }

    private static Button? FindEntryButton(DependencyObject? element)
    {
        if (element is Button button)
            return button;

        if (element is not DependencyObject parent)
            return null;

        for (var index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var result = FindEntryButton(System.Windows.Media.VisualTreeHelper.GetChild(parent, index));
            if (result is not null)
                return result;
        }

        return null;
    }

    private static string FormatItems(System.Collections.IList? items) =>
        items is null
            ? "[]"
            : $"[{string.Join(", ", items.Cast<object>().Select(item => $"{Identity(item)}:{GetItemTitle(item)}"))}]";

    private static string GetItemTitle(object? item) =>
        item?.GetType().GetProperty("Title")?.GetValue(item)?.ToString() ?? item?.ToString() ?? "<null>";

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
            Trace($"BUTTON LOADED kind={element.Tag} id={Identity(element)} item={Identity(element.DataContext)} title={GetItemTitle(element.DataContext)} size={element.ActualWidth:0.##}x{element.ActualHeight:0.##}");
    }

    private void OnTrackedButtonUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
            Trace($"BUTTON UNLOADED kind={element.Tag} id={Identity(element)} item={Identity(element.DataContext)} title={GetItemTitle(element.DataContext)}");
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

    private static string Identity(object? value) =>
        value is null ? "<null>" : RuntimeHelpers.GetHashCode(value).ToString("X");

    private static void Trace(string message) =>
        Debug.WriteLine($"[SYSTEM-DIAG {DateTime.Now:HH:mm:ss.fff}] {message}");
}

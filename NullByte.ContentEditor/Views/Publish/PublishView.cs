using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using NullByte.ContentEditor.ViewModels.Publish;

namespace NullByte.ContentEditor.Views.Publish;

public sealed class PublishView : UserControl
{
    public PublishView()
    {
        Content = BuildContent();
    }

    private Brush Brush(string key) => (Brush)FindResource(key);

    private TextBlock Label(string text, double size = 13, bool strong = false) =>
        new()
        {
            Text = text,
            Foreground = Brush("PrimaryTextBrush"),
            FontSize = size,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap
        };

    private Border Panel(UIElement child)
    {
        return new Border
        {
            Background = Brush("PanelBackgroundBrush"),
            BorderBrush = Brush("PanelBorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(16),
            Child = child
        };
    }

    private UIElement Section(string title, UIElement content)
    {
        var section = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        var heading = Label(title, 14, true);
        heading.Margin = new Thickness(0, 0, 0, 7);
        section.Children.Add(heading);
        section.Children.Add(Panel(content));
        return section;
    }

    private FrameworkElement BuildPage(params UIElement[] content)
    {
        var root = new DockPanel { LastChildFill = true, Margin = new Thickness(22, 18, 22, 12) };
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        heading.Children.Add(new TextBlock
        {
            Text = "DRAFTS & PUBLISH",
            Foreground = Brush("AccentBrush"),
            FontSize = 10,
            FontWeight = FontWeights.Bold
        });
        heading.Children.Add(Label("Review changes before publishing", 23, true));
        heading.Children.Add(Label(
            "Publish writes only dirty files from the active source package. Each file is validated and written independently; a failure never clears its draft.",
            12));
        DockPanel.SetDock(heading, Dock.Top);
        root.Children.Add(heading);

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        var stack = new StackPanel();
        foreach (var element in content)
        {
            if (element is FrameworkElement frameworkElement)
                frameworkElement.Margin = new Thickness(0, 0, 0, 12);
            stack.Children.Add(element);
        }

        scroll.Content = stack;
        root.Children.Add(scroll);
        return root;
    }

    private UIElement BuildContent()
    {
        var overview = new StackPanel();
        var counts = Label(string.Empty, 13, true);
        counts.SetBinding(TextBlock.TextProperty, new Binding(nameof(PublishViewModel.DirtyFileCount))
        {
            StringFormat = "Dirty files: {0}"
        });
        overview.Children.Add(counts);

        var errors = Label(string.Empty, 12);
        errors.SetBinding(TextBlock.TextProperty, new Binding(nameof(PublishViewModel.ErrorCount))
        {
            StringFormat = "Validation errors: {0}"
        });
        overview.Children.Add(errors);

        var warnings = Label(string.Empty, 12);
        warnings.SetBinding(TextBlock.TextProperty, new Binding(nameof(PublishViewModel.WarningCount))
        {
            StringFormat = "Warnings requiring acknowledgement: {0}"
        });
        overview.Children.Add(warnings);

        var ack = new CheckBox
        {
            Content = "I acknowledge the warnings for the current validation result.",
            Margin = new Thickness(0, 12, 0, 8),
            Foreground = Brush("PrimaryTextBrush")
        };
        ack.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(PublishViewModel.AcknowledgeWarnings))
        {
            Mode = BindingMode.TwoWay
        });
        ack.SetBinding(IsEnabledProperty, new Binding(nameof(PublishViewModel.WarningCount))
        {
            Converter = new System.Windows.Controls.BooleanToVisibilityConverter()
        });
        // The checkbox remains available for a publish attempt; the session ignores acknowledgement
        // unless warnings exist and the acknowledgement revision matches the current validation.
        ack.ClearValue(IsEnabledProperty);

        var publishButton = new Button
        {
            Content = "Publish dirty files",
            Padding = new Thickness(14, 8, 14, 8),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 4, 0, 8)
        };
        publishButton.SetBinding(Button.CommandProperty, new Binding(nameof(PublishViewModel.PublishCommand)));
        overview.Children.Add(ack);
        overview.Children.Add(publishButton);

        var status = Label(string.Empty, 13, true);
        status.SetBinding(TextBlock.TextProperty, new Binding(nameof(PublishViewModel.PublishStatus)));
        overview.Children.Add(status);

        var summary = Label(string.Empty, 12);
        summary.SetBinding(TextBlock.TextProperty, new Binding(nameof(PublishViewModel.PublishSummary)));
        overview.Children.Add(summary);

        var results = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            MinHeight = 180,
            MaxHeight = 320,
            Background = Brush("PanelBackgroundBrush"),
            Foreground = Brush("PrimaryTextBrush")
        };
        results.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(PublishViewModel.Results)));
        results.Columns.Add(new DataGridTextColumn
        {
            Header = "FILE",
            Binding = new Binding(nameof(Services.Content.ContentPublishFileResult.FileKey)),
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        });
        results.Columns.Add(new DataGridTextColumn
        {
            Header = "STATUS",
            Binding = new Binding(nameof(Services.Content.ContentPublishFileResult.Status)),
            Width = 180
        });
        results.Columns.Add(new DataGridTextColumn
        {
            Header = "DETAIL",
            Binding = new Binding(nameof(Services.Content.ContentPublishFileResult.Message)),
            Width = new DataGridLength(2, DataGridLengthUnitType.Star)
        });

        var target = new StackPanel();
        target.Children.Add(Label("Active source package", 12, true));
        target.Children.Add(Label("The manifest is used to resolve paths but is never modified by publishing.", 11));

        return BuildPage(
            Section("Publish gate", overview),
            Section("Per-file results", results),
            Section("Publish target", target));
    }
}

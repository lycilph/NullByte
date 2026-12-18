using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using NullByte.ContentEditor.ViewModels.Publish;

namespace NullByte.ContentEditor.Views.Publish;

public sealed class PublishView : UserControl
{
    public PublishView()
    {
        Content = BuildContent();
    }

    private FrameworkElement BuildPage(string eyebrow, string title, string description, params UIElement[] content)
    {
        var root = new DockPanel { LastChildFill = true, Margin = new Thickness(22, 18, 22, 12) };
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        heading.Children.Add(new TextBlock { Text = eyebrow.ToUpperInvariant(), Foreground = Brush("AccentBrush"), FontSize = 10, FontWeight = FontWeights.Bold });
        heading.Children.Add(new TextBlock { Text = title, Foreground = Brush("PrimaryTextBrush"), FontSize = 23, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 4) });
        heading.Children.Add(new TextBlock { Text = description, Foreground = Brush("SecondaryTextBrush"), TextWrapping = TextWrapping.Wrap, MaxWidth = 1100 });
        DockPanel.SetDock(heading, Dock.Top);
        root.Children.Add(heading);
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var stack = new StackPanel { Orientation = Orientation.Vertical };
        foreach (var element in content) { if (element is FrameworkElement frameworkElement) frameworkElement.Margin = new Thickness(0, 0, 0, 12); stack.Children.Add(element); }
        scroll.Content = stack;
        root.Children.Add(scroll);
        return root;
    }

    private Brush Brush(string key) => (Brush)FindResource(key);

    private UIElement Section(string title, UIElement content)
    {
        var section = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
        var heading = Label(title, 14, true);
        heading.Margin = new Thickness(0, 0, 0, 7);
        section.Children.Add(heading);
        section.Children.Add(Panel(content));
        return section;
    }

    private Border Panel(UIElement child, Thickness? padding = null)
    {
        var border = new Border { Background = Brush("PanelBackgroundBrush"), BorderBrush = Brush("PanelBorderBrush"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = padding ?? new Thickness(16), Child = child };
        return border;
    }

    private TextBlock Label(string text, double size = 13, bool strong = false) =>
        new() { Text = text, Foreground = Brush("PrimaryTextBrush"), FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };

    private UIElement BuildContent()
    {
        Border FileCard(string file, string status, string summary, string detail, string brushKey)
        {
            var card = new StackPanel();
            var header = new DockPanel();
            var statusText = Label(status, 10, true);
            statusText.Foreground = Brush(brushKey);
            DockPanel.SetDock(statusText, Dock.Right);
            header.Children.Add(statusText);
            header.Children.Add(Label(file, 13, true));
            card.Children.Add(header);
            card.Children.Add(Label(summary, 12));
            card.Children.Add(Label(detail, 11));
            var surface = Panel(card);
            surface.Margin = new Thickness(0, 0, 10, 0);
            return surface;
        }

        var fileCards = new UniformGrid { Columns = 3 };
        fileCards.Children.Add(FileCard("network.json", "✓ READY", "+ tidelane-exchange and harbor connection", "Reachability and required-port checks pass.", "AccentBrush"));
        fileCards.Children.Add(FileCard("progression.json", "⚠ WARNINGS", "+ market.inspect and first-tidelane-hack milestone", "Authored-only capability and five intentional empty-grant milestones require acknowledgement.", "WarningBrush"));
        fileCards.Children.Add(FileCard("narrative/events.json", "✕ BLOCKED", "+ system.tidelane-first-hack", "NB5xxx: {host} is not present in the selected fact payload.", "DangerBrush"));

        var fixFault = new CheckBox
        {
            Content = "Simulate fixing {host} in the Event wizard and re-running validation",
            Margin = new Thickness(0, 5, 0, 10),
            Foreground = Brush("PrimaryTextBrush")
        };
        fixFault.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(PublishViewModel.FixFault)) { Mode = BindingMode.TwoWay });

        var acknowledgeCapability = new CheckBox
        {
            Content = "Acknowledge: market.inspect is authored-only until Core wires a command",
            Margin = new Thickness(0, 5, 0, 5),
            Foreground = Brush("PrimaryTextBrush")
        };
        acknowledgeCapability.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(PublishViewModel.AcknowledgeCapability)) { Mode = BindingMode.TwoWay });

        var acknowledgeEmptyGrants = new CheckBox
        {
            Content = "Acknowledge: five shipped milestones intentionally grant no capabilities",
            Margin = new Thickness(0, 5, 0, 5),
            Foreground = Brush("PrimaryTextBrush")
        };
        acknowledgeEmptyGrants.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(PublishViewModel.AcknowledgeEmptyGrants)) { Mode = BindingMode.TwoWay });

        var gateStatus = Label(string.Empty, 12, true);
        gateStatus.SetBinding(TextBlock.TextProperty, new Binding(nameof(PublishViewModel.GateStatus)));
        var gateStatusStyle = new Style(typeof(TextBlock));
        gateStatusStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brush("DangerBrush")));
        var gateStatusWarning = new DataTrigger
        {
            Binding = new Binding(nameof(PublishViewModel.GateSeverity)),
            Value = "Warning"
        };
        gateStatusWarning.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brush("WarningBrush")));
        gateStatusStyle.Triggers.Add(gateStatusWarning);
        var gateStatusReady = new DataTrigger
        {
            Binding = new Binding(nameof(PublishViewModel.GateSeverity)),
            Value = "Ready"
        };
        gateStatusReady.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brush("AccentBrush")));
        gateStatusStyle.Triggers.Add(gateStatusReady);
        gateStatus.Style = gateStatusStyle;

        var simulatePublish = new Button
        {
            Content = "Simulate publish eligible files",
            Padding = new Thickness(14, 8, 14, 8),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        simulatePublish.SetBinding(Button.CommandProperty, new Binding(nameof(PublishViewModel.SimulatePublishCommand)));

        var result = Label(string.Empty, 11);
        result.SetBinding(TextBlock.TextProperty, new Binding(nameof(PublishViewModel.SimulationResult)));
        var resultStyle = new Style(typeof(TextBlock));
        resultStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brush("SecondaryTextBrush")));
        var resultCompleted = new DataTrigger
        {
            Binding = new Binding(nameof(PublishViewModel.SimulationCompleted)),
            Value = true
        };
        resultCompleted.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brush("AccentBrush")));
        resultStyle.Triggers.Add(resultCompleted);
        result.Style = resultStyle;

        var gateContent = new StackPanel();
        gateContent.Children.Add(Label("Errors block only their own dirty file. Warnings require explicit acknowledgement before publishing.", 12));
        gateContent.Children.Add(fixFault);
        gateContent.Children.Add(acknowledgeCapability);
        gateContent.Children.Add(acknowledgeEmptyGrants);
        gateContent.Children.Add(gateStatus);
        gateContent.Children.Add(simulatePublish);
        gateContent.Children.Add(result);

        var diff = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            MinHeight = 190,
            MaxHeight = 280,
            Background = Brush("PanelBackgroundBrush"),
            Foreground = Brush("PrimaryTextBrush"),
            ItemsSource = new[]
            {
                new DiffRow("+", "network.json", "Add server tidelane-exchange", "Ready"),
                new DiffRow("+", "network.json", "Add connection harbor → tidelane-exchange", "Ready"),
                new DiffRow("+", "progression.json", "Add market.inspect and first-tidelane-hack milestone", "Warnings"),
                new DiffRow("+", "narrative/events.json", "Add system.tidelane-first-hack", "Blocked"),
                new DiffRow("!", "narrative/events.json", "Unknown placeholder {host} · NB5xxx", "Error")
            }
        };
        diff.Columns.Add(new DataGridTextColumn { Header = "CHANGE", Binding = new Binding(nameof(DiffRow.Change)), Width = 75 });
        diff.Columns.Add(new DataGridTextColumn { Header = "FILE", Binding = new Binding(nameof(DiffRow.File)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        diff.Columns.Add(new DataGridTextColumn { Header = "SUMMARY", Binding = new Binding(nameof(DiffRow.Summary)), Width = new DataGridLength(2.5, DataGridLengthUnitType.Star) });
        diff.Columns.Add(new DataGridTextColumn { Header = "GATE", Binding = new Binding(nameof(DiffRow.Gate)), Width = 110 });

        var destination = new StackPanel();
        destination.Children.Add(Label("Source Content/*.json · contentId nullbyte.default · v1.0.0", 12, true));
        destination.Children.Add(Label("manifest.json is never written. Build-output copies under bin/ are never publish targets.", 11));

        return BuildPage("Drafts & publish · shell-level", "Review changes before publishing",
            "Inspect the per-file diff and validation result. The real editor publishes each eligible dirty file atomically; this prototype only simulates the gate and never writes files.",
            fileCards, Section("Validation gate", gateContent), Section("Diff vs source content", diff), Section("Publish target", destination));
    }


    private sealed record DiffRow(string Change, string File, string Summary, string Gate);

}

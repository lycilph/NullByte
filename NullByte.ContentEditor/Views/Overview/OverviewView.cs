using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;

namespace NullByte.ContentEditor.Views.Overview;

public sealed class OverviewView : UserControl
{
    public OverviewView()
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
        Border StatCard(string value, string caption, string note, string statusKey = "AccentBrush")
        {
            var content = new StackPanel();
            content.Children.Add(Label(value, 28, true));
            content.Children.Add(Label(caption, 12, true));
            var noteText = Label(note, 11);
            noteText.Foreground = Brush(statusKey);
            content.Children.Add(noteText);
            var card = Panel(content);
            card.Margin = new Thickness(0, 0, 10, 0);
            return card;
        }

        var stats = new UniformGrid { Columns = 4 };
        stats.Children.Add(StatCard("51", "Servers", "50 shipped + 1 NEW draft · 69 connections"));
        stats.Children.Add(StatCard("40", "Capabilities", "39 shipped + 1 NEW · 1 authored-only warning", "WarningBrush"));
        stats.Children.Add(StatCard("16", "Milestones", "15 shipped + 1 NEW · 5 empty grants acknowledged", "WarningBrush"));
        stats.Children.Add(StatCard("1", "Blocking error", "NB5xxx · unknown {host} in events.json", "DangerBrush"));

        var fileRows = new[]
        {
            new OverviewFileRow("network.json", "51 servers · 69 connections", "+ server + connection", "✓ Valid · reachable from home", "Editable"),
            new OverviewFileRow("progression.json", "40 capabilities · 16 milestones · 7 programs", "+ capability + milestone", "⚠ Authored-only capability; 5 shipped empty grants", "Editable"),
            new OverviewFileRow("narrative/events.json", "14 events", "+ system.tidelane-first-hack", "✕ NB5xxx · {host} is not in fact payload", "Editable"),
            new OverviewFileRow("narrative/discoveries.json", "3 discoveries", "—", "✓ Valid", "Read-only in overview"),
            new OverviewFileRow("narrative/dialogue.json", "10 entries", "—", "✓ Valid · catalog depth only", "Read-only in overview"),
            new OverviewFileRow("narrative/images.json", "1 image", "—", "✓ Valid", "Read-only in overview"),
            new OverviewFileRow("activities.json", "4 facilities · 8 courses · 3 companies · 6 crimes", "—", "Out of v1 editing slice", "Read-only"),
            new OverviewFileRow("balance.json", "Scalar tuning", "—", "Out of v1 editing slice", "Read-only"),
            new OverviewFileRow("factions.json", "8 factions", "—", "Out of v1 editing slice", "Read-only"),
            new OverviewFileRow("augmentations.json", "25 augmentations", "—", "Out of v1 editing slice", "Read-only"),
            new OverviewFileRow("manifest.json", "nullbyte.default · v1.0.0", "Never dirty", "✓ Identity verified", "Never written")
        };

        var files = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            MinHeight = 330,
            MaxHeight = 430,
            Background = Brush("PanelBackgroundBrush"),
            Foreground = Brush("PrimaryTextBrush"),
            ItemsSource = fileRows
        };
        files.Columns.Add(new DataGridTextColumn { Header = "FILE", Binding = new Binding(nameof(OverviewFileRow.File)), Width = new DataGridLength(1.25, DataGridLengthUnitType.Star) });
        files.Columns.Add(new DataGridTextColumn { Header = "CONTENTS", Binding = new Binding(nameof(OverviewFileRow.Contents)), Width = new DataGridLength(1.8, DataGridLengthUnitType.Star) });
        files.Columns.Add(new DataGridTextColumn { Header = "SESSION DRAFT", Binding = new Binding(nameof(OverviewFileRow.Draft)), Width = new DataGridLength(1.6, DataGridLengthUnitType.Star) });
        files.Columns.Add(new DataGridTextColumn { Header = "HEALTH", Binding = new Binding(nameof(OverviewFileRow.Health)), Width = new DataGridLength(2, DataGridLengthUnitType.Star) });
        files.Columns.Add(new DataGridTextColumn { Header = "SCOPE", Binding = new Binding(nameof(OverviewFileRow.Scope)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });

        var coverage = new UniformGrid { Columns = 2 };
        coverage.Children.Add(CoverageItem("✕ ERROR", "Event placeholders match fact payload", "{host} is not supplied by server.hack-completed. This is the single seeded blocker.", "DangerBrush"));
        coverage.Children.Add(CoverageItem("✓ PASS", "Server network reachability", "tidelane-exchange is connected through harbor; all shipped servers are reachable.", "AccentBrush"));
        coverage.Children.Add(CoverageItem("⚠ WARNING", "Authored-only capability", "market.inspect is granted by the new milestone, but no Core command consumes it yet.", "WarningBrush"));
        coverage.Children.Add(CoverageItem("⚠ WARNING", "Milestones granting no capabilities", "Five shipped milestones intentionally grant an empty list; review and acknowledge on Publish.", "WarningBrush"));
        coverage.Children.Add(CoverageItem("✓ PASS", "References and identifiers", "Representative draft IDs are unique and the shown references resolve.", "AccentBrush"));
        coverage.Children.Add(CoverageItem("ⓘ INFO", "Manifest coverage", "All manifest entries are represented. activities, balance, factions and augmentations remain read-only.", "SecondaryTextBrush"));

        var chain = new StackPanel();
        chain.Children.Add(Label("home  →  harbor  →  tidelane-exchange (NEW)", 13, true));
        chain.Children.Add(Label("server.hack-completed  →  expansion.market.first-tidelane-hack  →  market.inspect  →  system.tidelane-first-hack", 12));
        chain.Children.Add(Label("The event message currently contains the only blocking placeholder issue. Fixing it clears the narrative/events.json gate; the other two dirty files are independently valid with warnings.", 11));

        return BuildPage("Whole-content health", "Whole content at a glance",
            "A representative manifest-wide view of shipped content, this session's drafts, validation health and the v1 editing boundary. Counts are illustrative UI data, not loaded from disk.",
            stats, Section("Per-file health", files),
            Section("Coverage checks", coverage),
            Section("Current content beat", chain));

        StackPanel CoverageItem(string status, string title, string detail, string brushKey)
        {
            var item = new StackPanel();
            var statusText = Label(status, 14, true);
            statusText.Foreground = Brush(brushKey);
            statusText.Margin = new Thickness(0, 0, 0, 7);
            item.Children.Add(statusText);
            var details = new StackPanel();
            details.Children.Add(Label(title, 13, true));
            details.Children.Add(Label(detail, 11));
            item.Children.Add(Panel(details));
            return item;
        }
    }


    private sealed record OverviewFileRow(string File, string Contents, string Draft, string Health, string Scope);

}

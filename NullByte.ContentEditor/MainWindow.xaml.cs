using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using MahApps.Metro.Controls;
using Nodify;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls.Primitives;

namespace NullByte.ContentEditor;

public partial class MainWindow : MetroWindow
{
    private readonly Dictionary<string, ObservableCollection<CatalogRow>> catalogs;
    private ICollectionView? currentView;

    public MainWindow()
    {
        InitializeComponent();
        catalogs = CreateSampleCatalogs();
        SetCategory("Servers");
        CatalogGrid.SelectedIndex = 0;
    }


    private void Surface_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string surface }) return;

        foreach (var tab in TabStrip.Children.OfType<ToggleButton>())
        {
            tab.IsChecked = string.Equals(tab.Tag as string, surface, StringComparison.Ordinal);
        }

        SurfaceLabel.Text = $"  /  {surface.ToUpperInvariant()}";
        if (surface == "Workspace")
        {
            PageHost.Visibility = Visibility.Collapsed;
            WorkspaceSurface.Visibility = Visibility.Visible;
            return;
        }

        WorkspaceSurface.Visibility = Visibility.Collapsed;
        PageHost.Content = surface switch
        {
            "Graph" => BuildGraphPage(),
            "Server wizard" => BuildServerWizard(),
            "Event wizard" => BuildEventWizard(),
            "Overview" => BuildOverviewPage(),
            "Publish" => BuildPublishPage(),
            _ => BuildOverviewPage()
        };
        PageHost.Visibility = Visibility.Visible;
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
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        var stack = new StackPanel { Orientation = Orientation.Vertical };
        foreach (var element in content) { if (element is FrameworkElement frameworkElement) frameworkElement.Margin = new Thickness(0, 0, 0, 12); stack.Children.Add(element); }
        scroll.Content = stack;
        root.Children.Add(scroll);
        return root;
    }

    private Brush Brush(string key) => (Brush)FindResource(key);

    private Border Panel(UIElement child, Thickness? padding = null)
    {
        var border = new Border { Background = Brush("PanelBackgroundBrush"), BorderBrush = Brush("PanelBorderBrush"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = padding ?? new Thickness(16), Child = child };
        return border;
    }

    private TextBlock Label(string text, double size = 13, bool strong = false) =>
        new() { Text = text, Foreground = Brush("PrimaryTextBrush"), FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };

    private UIElement BuildGraphPage()
    {
        var layout = new Grid();
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });

        var graphNodes = new ObservableCollection<GraphNode>
        {
            new("home", "HOME", "root · 0 GB", new Point(50, 80), "Network", "network.json", "Starting point for the player's network.", "✓ Valid", new(), new()),
            new("n00dles", "N00DLES", "money · 4 GB", new Point(330, 80), "Network", "network.json", "Early-game target reachable from home.", "✓ Valid", new(), new()),
            new("harbor", "HARBOR", "sql · ssh · 16 GB", new Point(610, 80), "Network", "network.json", "Mid-game server with SQL and SSH ports.", "✓ Valid", new(), new()),
            new("tidelane-exchange", "TIDELANE", "NEW · draft · 16 GB", new Point(890, 80), "Network", "network.json", "New server draft connected from harbor.", "● Draft · awaiting validation", new(), new()),
            new("tutorial.network.first-hack", "FIRST HACK", "milestone", new Point(330, 270), "Progression", "progression.json", "Triggered by a successful server hack.", "✓ Valid", new(), new()),
            new("system.tidelane-first-hack", "FIRST EXTERNAL ACTION", "event · {host} error", new Point(700, 270), "Narrative", "narrative/events.json", "Narrative event for the first successful Tidelane hack.", "✕ Unknown placeholder {host}", new(), new())
        };

        var graphConnections = new ObservableCollection<GraphConnection>
        {
            new(graphNodes[0].OutputConnector, graphNodes[1].InputConnector, "Network", "home → n00dles"),
            new(graphNodes[1].OutputConnector, graphNodes[2].InputConnector, "Network", "n00dles → harbor"),
            new(graphNodes[2].OutputConnector, graphNodes[3].InputConnector, "Network", "harbor → tidelane-exchange"),
            new(graphNodes[1].OutputConnector, graphNodes[4].InputConnector, "Progression", "successful hack → first-hack milestone"),
            new(graphNodes[4].OutputConnector, graphNodes[5].InputConnector, "Narrative", "milestone → narrative event"),
            new(graphNodes[2].OutputConnector, graphNodes[5].InputConnector, "Narrative", "Tidelane hack fact → narrative event")
        };

        var editor = new NodifyEditor
        {
            ItemsSource = graphNodes,
            Connections = graphConnections,
            Background = Brush("WindowBackgroundBrush"),
            MinHeight = 470,
            MinWidth = 1120
        };

        var containerStyle = new Style(typeof(ItemContainer));
        containerStyle.Setters.Add(new Setter(ItemContainer.LocationProperty, new Binding("Location")));
        containerStyle.Setters.Add(new Setter(ItemContainer.IsDraggableProperty, false));
        editor.ItemContainerStyle = containerStyle;

        var template = new DataTemplate(typeof(GraphNode));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, Brush("PanelBackgroundBrush"));
        border.SetValue(Border.BorderBrushProperty, Brush("PanelBorderBrush"));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        border.SetValue(Border.PaddingProperty, new Thickness(12));
        border.SetValue(FrameworkElement.WidthProperty, 190d);
        var nodeStack = new FrameworkElementFactory(typeof(StackPanel));
        var nodeTitle = new FrameworkElementFactory(typeof(TextBlock));
        nodeTitle.SetBinding(TextBlock.TextProperty, new Binding("Title"));
        nodeTitle.SetValue(TextBlock.ForegroundProperty, Brush("AccentBrush"));
        nodeTitle.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
        nodeStack.AppendChild(nodeTitle);
        var nodeSub = new FrameworkElementFactory(typeof(TextBlock));
        nodeSub.SetBinding(TextBlock.TextProperty, new Binding("Subtitle"));
        nodeSub.SetValue(TextBlock.ForegroundProperty, Brush("SecondaryTextBrush"));
        nodeSub.SetValue(TextBlock.MarginProperty, new Thickness(0, 5, 0, 0));
        nodeStack.AppendChild(nodeSub);
        border.AppendChild(nodeStack);

        var nodeChrome = new FrameworkElementFactory(typeof(DockPanel));
        var input = new FrameworkElementFactory(typeof(NodeInput));
        input.SetValue(DockPanel.DockProperty, Dock.Left);
        input.SetValue(FrameworkElement.WidthProperty, 12d);
        input.SetValue(FrameworkElement.HeightProperty, 12d);
        input.SetBinding(FrameworkElement.DataContextProperty, new Binding("InputConnector"));
        input.SetBinding(NodeInput.AnchorProperty, new Binding("Anchor") { Mode = BindingMode.OneWayToSource });
        input.SetBinding(NodeInput.IsConnectedProperty, new Binding("IsConnected"));
        nodeChrome.AppendChild(input);

        var output = new FrameworkElementFactory(typeof(NodeOutput));
        output.SetValue(DockPanel.DockProperty, Dock.Right);
        output.SetValue(FrameworkElement.WidthProperty, 12d);
        output.SetValue(FrameworkElement.HeightProperty, 12d);
        output.SetBinding(FrameworkElement.DataContextProperty, new Binding("OutputConnector"));
        output.SetBinding(NodeOutput.AnchorProperty, new Binding("Anchor") { Mode = BindingMode.OneWayToSource });
        output.SetBinding(NodeOutput.IsConnectedProperty, new Binding("IsConnected"));
        nodeChrome.AppendChild(output);
        nodeChrome.AppendChild(border);

        template.VisualTree = nodeChrome;
        editor.ItemTemplate = template;

        var connectionTemplate = new DataTemplate(typeof(GraphConnection));
        var connection = new FrameworkElementFactory(typeof(Connection));
        connection.SetBinding(Connection.SourceProperty, new Binding("Source.Anchor"));
        connection.SetBinding(Connection.TargetProperty, new Binding("Target.Anchor"));
        connection.SetValue(Shape.StrokeProperty, Brush("AccentBrush"));
        connection.SetValue(Shape.StrokeThicknessProperty, 2d);
        connectionTemplate.VisualTree = connection;
        editor.ConnectionTemplate = connectionTemplate;

        var inspector = new StackPanel();
        inspector.Children.Add(Label("LAYERS", 10, true));
        var layerChecks = new Dictionary<string, CheckBox>();
        foreach (var layer in new[] { "Network", "Progression", "Narrative" })
        {
            var check = new CheckBox
            {
                Content = layer,
                IsChecked = true,
                Foreground = Brush("PrimaryTextBrush"),
                Margin = new Thickness(0, 8, 0, 4)
            };
            layerChecks.Add(layer, check);
            inspector.Children.Add(check);
        }

        inspector.Children.Add(new Separator { Margin = new Thickness(0, 16, 0, 12) });
        inspector.Children.Add(Label("SELECTED NODE", 10, true));
        var selectedId = Label("system.tidelane-first-hack", 15, true);
        var selectedKind = Label("Narrative event · narrative/events.json");
        var selectedDescription = Label("Narrative event for the first successful Tidelane hack.");
        var selectedValidation = Label("✕ Unknown placeholder {host}", 12);
        selectedValidation.Foreground = Brush("DangerBrush");
        inspector.Children.Add(selectedId);
        inspector.Children.Add(selectedKind);
        inspector.Children.Add(selectedDescription);
        inspector.Children.Add(selectedValidation);

        void RefreshGraph()
        {
            var visibleLayers = layerChecks
                .Where(pair => pair.Value.IsChecked == true)
                .Select(pair => pair.Key)
                .ToHashSet(StringComparer.Ordinal);

            editor.ItemsSource = graphNodes.Where(node => visibleLayers.Contains(node.Layer)).ToArray();
            editor.Connections = graphConnections.Where(connection => visibleLayers.Contains(connection.Layer)).ToArray();

            if (editor.SelectedItem is GraphNode selected && !visibleLayers.Contains(selected.Layer))
            {
                editor.SelectedItem = null;
                ShowSelectedNode(null);
            }
        }

        void ShowSelectedNode(GraphNode? node)
        {
            selectedId.Text = node?.Id ?? "No node selected";
            selectedKind.Text = node is null ? "Select a node on the graph to inspect it." : $"{node.Layer} · {node.File}";
            selectedDescription.Text = node?.Description ?? string.Empty;
            selectedValidation.Text = node?.Validation ?? string.Empty;
            selectedValidation.Foreground = Brush(node?.Validation.StartsWith("✕", StringComparison.Ordinal) == true
                ? "DangerBrush"
                : "SecondaryTextBrush");
        }

        editor.SelectionChanged += (_, _) => ShowSelectedNode(editor.SelectedItem as GraphNode);
        foreach (var check in layerChecks.Values)
            check.Checked += (_, _) => RefreshGraph();
        foreach (var check in layerChecks.Values)
            check.Unchecked += (_, _) => RefreshGraph();

        editor.SelectedItem = graphNodes.Last();
        ShowSelectedNode(graphNodes.Last());
        Grid.SetColumn(editor, 0);
        layout.Children.Add(Panel(editor, new Thickness(8)));
        Grid.SetColumn(inspector, 1);
        layout.Children.Add(Panel(inspector));
        var root = new DockPanel { LastChildFill = true, Margin = new Thickness(22, 18, 22, 12) };
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        heading.Children.Add(new TextBlock { Text = "A VIEW · SHARED DRAFT GRAPH", Foreground = Brush("AccentBrush"), FontSize = 10, FontWeight = FontWeights.Bold });
        heading.Children.Add(new TextBlock { Text = "Atlas canvas — nullbyte.default", Foreground = Brush("PrimaryTextBrush"), FontSize = 23, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 4) });
        heading.Children.Add(new TextBlock { Text = "Representative network, progression and narrative relationships. Select a node to inspect its source and validation state; toggle layers to focus the canvas. Positions are editor-only.", Foreground = Brush("SecondaryTextBrush"), TextWrapping = TextWrapping.Wrap, MaxWidth = 1100 });
        DockPanel.SetDock(heading, Dock.Top);
        root.Children.Add(heading);
        root.Children.Add(layout);
        return root;
    }

    private UIElement BuildServerWizard()
    {
        var form = new Grid();
        form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });
        var fields = new StackPanel();
        fields.Children.Add(Label("STEP 1  /  TEMPLATE", 10, true));
        fields.Children.Add(Label("Start from an existing server or a clean template.", 14));
        fields.Children.Add(new ComboBox { ItemsSource = new[] { "Clone harbor", "Standard server", "High-security server" }, SelectedIndex = 0, Margin = new Thickness(0, 8, 0, 18), Padding = new Thickness(8) });
        fields.Children.Add(Label("HOSTNAME", 10, true));
        fields.Children.Add(new TextBox { Text = "tidelane-exchange", Margin = new Thickness(0, 8, 0, 18), Padding = new Thickness(8), FontFamily = new FontFamily("Consolas") });
        fields.Children.Add(Label("ECONOMY & DIFFICULTY", 10, true));
        fields.Children.Add(new TextBox { Text = "Max money: 625000    Difficulty: 13    Required level: 26", Margin = new Thickness(0, 8, 0, 18), Padding = new Thickness(8) });
        fields.Children.Add(Label("WIRING", 10, true));
        fields.Children.Add(new TextBox { Text = "Connect from: harbor", Margin = new Thickness(0, 8, 0, 8), Padding = new Thickness(8) });
        fields.Children.Add(new TextBlock { Text = "Required ports must not exceed available ports.", Foreground = Brush("SecondaryTextBrush") });
        Grid.SetColumn(fields, 0);
        form.Children.Add(Panel(fields));
        var preview = new StackPanel();
        preview.Children.Add(Label("NETWORK PREVIEW", 10, true));
        preview.Children.Add(Label("harbor  ─────▶  tidelane-exchange", 16, true));
        preview.Children.Add(Label("analyze tidelane-exchange", 12));
        preview.Children.Add(Label("Hostname: tidelane-exchange"));
        preview.Children.Add(Label("Money: $625,000"));
        preview.Children.Add(Label("Difficulty: 13"));
        preview.Children.Add(Label("Ports: http · sql · ssh"));
        preview.Children.Add(Label("Draft destination: network.json"));
        Grid.SetColumn(preview, 1);
        form.Children.Add(Panel(preview));
        return BuildPage("Wizard 1 of 2 · network", "Add server + connection", "A guided path for staging a server and its connection in the network draft. The preview is representative; no files are written.", form,
            new TextBlock { Text = "STEP 1  Template     →     STEP 2  Identity     →     STEP 3  Tuning     →     STEP 4  Wiring     →     STEP 5  Review", Foreground = Brush("AccentBrush"), FontWeight = FontWeights.SemiBold });
    }

    private UIElement BuildEventWizard()
    {
        var form = new Grid();
        form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });
        var fields = new StackPanel();
        fields.Children.Add(Label("EVENT ID", 10, true));
        fields.Children.Add(new TextBox { Text = "system.tidelane-first-hack", Padding = new Thickness(8), Margin = new Thickness(0, 6, 0, 14) });
        fields.Children.Add(Label("TRIGGER FACT", 10, true));
        fields.Children.Add(new ComboBox { ItemsSource = new[] { "server.hack-completed", "server.root-access-gained", "network.servers-discovered" }, SelectedIndex = 0, Padding = new Thickness(8), Margin = new Thickness(0, 6, 0, 14) });
        fields.Children.Add(Label("FILTERS", 10, true));
        fields.Children.Add(new TextBox { Text = "succeeded = true\\ntargetHostname = tidelane-exchange", AcceptsReturn = true, Height = 65, Padding = new Thickness(8), Margin = new Thickness(0, 6, 0, 14) });
        fields.Children.Add(Label("MESSAGE TEMPLATE", 10, true));
        var message = new TextBox { Text = "First access to {host} transferred {moneyTransferred}.", AcceptsReturn = true, Height = 95, Padding = new Thickness(8), Margin = new Thickness(0, 6, 0, 8), FontFamily = new FontFamily("Consolas") };
        fields.Children.Add(message);
        fields.Children.Add(Label("Unknown placeholders are reported as errors.", 11));
        Grid.SetColumn(fields, 0);
        form.Children.Add(Panel(fields));
        var preview = new StackPanel();
        preview.Children.Add(Label("LIVE TERMINAL PREVIEW", 10, true));
        preview.Children.Add(Label("nullbyte@tidelane-exchange:~$", 12));
        var rendered = Label("First access to {host} transferred $625,000.", 14);
        rendered.Foreground = Brush("DangerBrush");
        preview.Children.Add(rendered);
        preview.Children.Add(Label("✕ Unknown placeholder: {host}", 11));
        preview.Children.Add(Label("Fact payload: hostname · targetHostname · moneyTransferred"));
        Grid.SetColumn(preview, 1);
        form.Children.Add(Panel(preview));
        message.TextChanged += (_, _) =>
        {
            var unknown = message.Text.Contains("{host}", StringComparison.Ordinal);
            rendered.Text = message.Text.Replace("{moneyTransferred}", "$625,000").Replace("{targetHostname}", "tidelane-exchange");
            rendered.Foreground = Brush(unknown ? "DangerBrush" : "AccentBrush");
        };
        return BuildPage("Wizard 2 of 2 · narrative", "Add narrative event", "Configure a fact trigger, filters, delivery and message. This screen demonstrates the placeholder feedback loop without running validation.", form,
            Label("STEP 1  Template     →     STEP 2  Fact     →     STEP 3  Filters     →     STEP 4  Delivery     →     STEP 5  Message & preview", 12, true));
    }

    private UIElement BuildOverviewPage()
    {
        var grid = new UniformGrid { Columns = 4 };
        foreach (var (value, caption) in new[] { ("51", "Servers · 50 shipped +1 draft"), ("69", "Connections"), ("40", "Capabilities"), ("18", "Narrative events") })
        {
            var stat = new StackPanel();
            stat.Children.Add(Label(value, 27, true));
            stat.Children.Add(Label(caption, 11));
            grid.Children.Add(Panel(stat));
        }
        var detail = new StackPanel();
        detail.Children.Add(Label("CONTENT HEALTH", 10, true));
        foreach (var row in new[] { "network.json        ✓  51 servers · 69 connections", "progression.json    ⚠  2 warnings · 40 capabilities", "narrative/events    ✕  1 error · 18 events", "manifest.json       ✓  7 content files · read-only" })
            detail.Children.Add(Label(row, 13));
        detail.Children.Add(Label("Coverage: all manifest entries represented. Four out-of-scope files remain read-only.", 12));
        return BuildPage("Whole-content health", "Content overview", "Representative counts and per-file health across the content manifest.", grid, Panel(detail));
    }

    private UIElement BuildPublishPage()
    {
        var stack = new StackPanel();
        stack.Children.Add(Label("PUBLISH GATE", 10, true));
        stack.Children.Add(Label("✕ BLOCKED — 1 error prevents publishing narrative/events.json", 16, true));
        stack.Children.Add(Label("Each dirty file is validated and written atomically on publish. This prototype does not write files.", 12));
        var diff = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column, MinHeight = 210, Background = Brush("PanelBackgroundBrush"), Foreground = Brush("PrimaryTextBrush") };
        diff.Columns.Add(new DataGridTextColumn { Header = "Change", Binding = new Binding("Change"), Width = 90 });
        diff.Columns.Add(new DataGridTextColumn { Header = "File", Binding = new Binding("File"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        diff.Columns.Add(new DataGridTextColumn { Header = "Summary", Binding = new Binding("Summary"), Width = new DataGridLength(2, DataGridLengthUnitType.Star) });
        diff.ItemsSource = new[]
        {
            new DiffRow("+", "network.json", "Add server tidelane-exchange and connection from harbor"),
            new DiffRow("+", "progression.json", "Add milestone expansion.market.first-tidelane-hack"),
            new DiffRow("+", "narrative/events.json", "Add system.tidelane-first-hack"),
            new DiffRow("!", "narrative/events.json", "Unknown placeholder {host} — NB5xxx")
        };
        stack.Children.Add(Panel(diff));
        stack.Children.Add(Label("✓ network.json — ready     ⚠ progression.json — warnings only     ✕ narrative/events.json — blocked", 12));
        return BuildPage("Drafts & publish · shell-level", "Publish drafts → source Content/*.json", "Diff preview and per-file validation gate. The action is intentionally simulated in this UI-only phase.", Panel(stack));
    }

    private sealed record GraphNode(string Id, string Title, string Subtitle, Point Location, string Layer, string File, string Description, string Validation, NetworkMapConnector InputConnector, NetworkMapConnector OutputConnector);
    private sealed record GraphConnection(NetworkMapConnector Source, NetworkMapConnector Target, string Layer, string Label);
    private sealed class NetworkMapConnector
    {
        public Point Anchor { get; set; }
        public bool IsConnected => true;
    }
    private sealed record DiffRow(string Change, string File, string Summary);

    private void Category_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string category })
        {
            SetCategory(category);
        }
    }

    private void SetCategory(string category)
    {
        if (!catalogs.TryGetValue(category, out var rows))
        {
            return;
        }

        CatalogTitle.Text = category;
        CatalogSubtitle.Text = category switch
        {
            "Servers" or "Connections" => "network.json · representative excerpt",
            "Milestones" or "Capabilities" or "Programs" => "progression.json · representative excerpt",
            _ => "narrative/*.json · representative excerpt"
        };

        CatalogGrid.ItemsSource = rows;
        currentView = CollectionViewSource.GetDefaultView(rows);
        currentView.Filter = FilterRow;
        SearchBox.Text = string.Empty;
        UpdateResultCount();
        CatalogGrid.SelectedIndex = rows.Count > 0 ? 0 : -1;
    }

    private bool FilterRow(object item)
    {
        if (item is not CatalogRow row || string.IsNullOrWhiteSpace(SearchBox.Text))
        {
            return true;
        }

        var query = SearchBox.Text.Trim();
        return row.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Primary.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Secondary.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.State.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        currentView?.Refresh();
        UpdateResultCount();
    }

    private void UpdateResultCount()
    {
        ResultCount.Text = currentView is null ? string.Empty : $"{currentView.Cast<object>().Count()} items";
    }

    private void CatalogGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CatalogGrid.SelectedItem is not CatalogRow row)
        {
            return;
        }

        DetailTitle.Text = row.Id;
        DetailSubtitle.Text = $"""{row.Kind} · {row.State}""";
        DetailMoney.Text = row.Money;
        DetailDifficulty.Text = row.Difficulty;
        DetailLevel.Text = row.Level;
        DetailRam.Text = row.Ram;
        DetailPorts.Text = row.Ports;
        DetailConnections.Text = row.Connections;
        DetailReferences.Text = row.References;
        DetailValidation.Text = row.Validation;
        JsonPanel.Text = row.JsonPreview;
    }

    private void DrawerTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tab })
        {
            return;
        }

        ProblemsPanel.Visibility = tab == "Problems" ? Visibility.Visible : Visibility.Collapsed;
        JsonPanel.Visibility = tab == "JSON" ? Visibility.Visible : Visibility.Collapsed;
        OutputPanel.Visibility = tab == "Output" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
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

    private static Dictionary<string, ObservableCollection<CatalogRow>> CreateSampleCatalogs()
    {
        static CatalogRow Row(string id, string primary, string secondary, string state, string kind,
            string money = "—", string difficulty = "—", string level = "—", string ram = "—",
            string ports = "—", string connections = "—", string references = "—", string validation = "✓ Valid",
            string json = """{ }""") =>
            new(id, primary, secondary, state, kind, money, difficulty, level, ram, ports, connections,
                references, validation, json);

        return new Dictionary<string, ObservableCollection<CatalogRow>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Servers"] = new()
            {
                Row("tidelane-exchange", "$625,000", "http · sql · ssh", "NEW · draft", "Server", "$625,000", "13", "26", "16 GB", "http · sql · ssh", "harbor → tidelane-exchange", "Connection: harbor → tidelane-exchange", "● Draft · awaiting validation", """{ "hostname": "tidelane-exchange", "maxMoney": 625000, "difficulty": 13 }"""),
                Row("home", "$0", "—", "Anchor", "Server", "$0", "0", "1", "8 GB", "—", "home → n00dles", "Connections: n00dles, kiosk-04, campus-wifi", "✓ Valid", """{ "hostname": "home", "maxMoney": 0 }"""),
                Row("n00dles", "$50,000", "—", "✓ Valid", "Server", "$50,000", "3", "1", "4 GB", "—", "n00dles → foodnstuff", "Connection: home → n00dles", "✓ Valid", """{ "hostname": "n00dles", "maxMoney": 50000 }"""),
                Row("foodnstuff", "$100,000", "—", "✓ Valid", "Server", "$100,000", "5", "5", "8 GB", "—", "foodnstuff → sigma-cosmetics", "Connection: n00dles → foodnstuff", "✓ Valid", """{ "hostname": "foodnstuff", "maxMoney": 100000 }"""),
                Row("sigma-cosmetics", "$150,000", "smtp", "✓ Valid", "Server", "$150,000", "7", "10", "8 GB", "smtp", "sigma-cosmetics → joesguns", "Connection: foodnstuff → sigma-cosmetics", "✓ Valid", """{ "hostname": "sigma-cosmetics", "ports": ["smtp"] }"""),
                Row("joesguns", "$250,000", "http · sql", "✓ Valid", "Server", "$250,000", "9", "15", "16 GB", "http · sql", "joesguns → harbor", "Connection: sigma-cosmetics → joesguns", "✓ Valid", """{ "hostname": "joesguns", "ports": ["http", "sql"] }"""),
                Row("harbor", "$425,000", "sql · ssh", "✓ Valid", "Server", "$425,000", "11", "22", "16 GB", "sql · ssh", "harbor → ledgerline", "Connection: joesguns → harbor", "✓ Valid", """{ "hostname": "harbor", "ports": ["sql", "ssh"] }"""),
                Row("ledgerline", "$1,150,000", "ssh · ftp", "✓ Valid", "Server", "$1,150,000", "19", "48", "32 GB", "ssh · ftp", "harbor → ledgerline", "Connection: harbor → ledgerline", "✓ Valid", """{ "hostname": "ledgerline", "ports": ["ssh", "ftp"] }""")
            },
            ["Connections"] = new()
            {
                Row("harbor → tidelane-exchange", "harbor", "tidelane-exchange", "NEW · draft", "Connection", connections: "harbor ↔ tidelane-exchange", references: "Server: tidelane-exchange", validation: "● Draft", json: """{ "from": "harbor", "to": "tidelane-exchange" }"""),
                Row("home → n00dles", "home", "n00dles", "✓ Valid", "Connection", connections: "home ↔ n00dles", json: """{ "from": "home", "to": "n00dles" }"""),
                Row("joesguns → harbor", "joesguns", "harbor", "✓ Valid", "Connection", connections: "joesguns ↔ harbor", json: """{ "from": "joesguns", "to": "harbor" }""")
            },
            ["Milestones"] = new()
            {
                Row("expansion.market.first-tidelane-hack", "server.hack-completed", "succeeded=true · targetHostname=tidelane-exchange", "NEW · draft", "Milestone", references: "Grants market.inspect", validation: "● Draft", json: """{ "id": "expansion.market.first-tidelane-hack", "factId": "server.hack-completed" }"""),
                Row("tutorial.network.first-hack", "server.hack-completed", "succeeded=true", "✓ Valid", "Milestone", references: "Grants files.navigation, files.read, files.manage", json: """{ "id": "tutorial.network.first-hack" }"""),
                Row("tutorial.expansion.first-cloud-server", "cloud.server-purchased", "—", "⚠ Warning", "Milestone", references: "No capabilities granted", validation: "⚠ Grants an empty list", json: """{ "id": "tutorial.expansion.first-cloud-server", "grants": [] }""")
            },
            ["Capabilities"] = new()
            {
                Row("market.inspect", "Inspect market", "Authored data only", "NEW · draft", "Capability", references: "Granted by expansion.market.first-tidelane-hack", validation: "⚠ Unwired verb", json: """{ "id": "market.inspect", "name": "Inspect market" }"""),
                Row("network.scan", "Network scan", "Discover connected hosts", "✓ Valid", "Capability", json: """{ "id": "network.scan" }"""),
                Row("server.root-access", "Root access", "Open ports and NUKE", "✓ Valid", "Capability", json: """{ "id": "server.root-access" }""")
            },
            ["Programs"] = new()
            {
                Row("httpworm", "HTTP port opener", "$500,000", "✓ Valid", "Program", json: """{ "id": "httpworm" }"""),
                Row("sqlinject", "SQL port opener", "$1,500,000", "✓ Valid", "Program", json: """{ "id": "sqlinject" }""")
            },
            ["Events"] = new()
            {
                Row("system.tidelane-first-hack", "server.hack-completed", "run · {targetHostname} {moneyTransferred} {host}", "✕ Error", "Narrative event", validation: "✕ Unknown placeholder {host}", json: """{ "id": "system.tidelane-first-hack", "message": "... {host}" }"""),
                Row("system.root-access", "server.root-access-gained", "run · {hostname}", "✓ Valid", "Narrative event", json: """{ "id": "system.root-access" }"""),
                Row("system.network-discovered", "network.servers-discovered", "run · {hostnames}", "✓ Valid", "Narrative event", json: """{ "id": "system.network-discovered" }""")
            },
            ["Discoveries"] = new()
            {
                Row("market-ledger", "Market ledger", "system.tidelane-first-hack", "✓ Valid", "Discovery", json: """{ "id": "market-ledger" }"""),
                Row("network-map", "Network map", "network.servers-discovered", "✓ Valid", "Discovery", json: """{ "id": "network-map" }""")
            },
            ["Dialogue entries"] = new()
            {
                Row("baseline.greeting", "Baseline", "introductory dialogue", "✓ Valid", "Dialogue entry", json: """{ "id": "baseline.greeting" }""")
            },
            ["Images"] = new()
            {
                Row("system-logo", "System logo", "images/system-logo.png", "✓ Valid", "Image", json: """{ "id": "system-logo" }""")
            }
        };
    }

    private sealed record CatalogRow(
        string Id, string Primary, string Secondary, string State, string Kind,
        string Money, string Difficulty, string Level, string Ram, string Ports,
        string Connections, string References, string Validation, string JsonPreview);
}

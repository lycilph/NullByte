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


    private void WorkspaceSurface_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var splitterHeight = e.NewSize.Height * 0.9;
        LeftPanelSplitter.Height = splitterHeight;
        RightPanelSplitter.Height = splitterHeight;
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
            "Wizards" => BuildWizardsPage(),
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

    private UIElement BuildGraphPage() => new GraphAtlasView();

    private UIElement BuildWizardsPage()
    {
        UIElement WizardCard(string title, string subtitle, string description, string destination, string status, RoutedEventHandler? open = null)
        {
            var content = new StackPanel();
            content.Children.Add(Label(subtitle.ToUpperInvariant(), 10, true));
            var titleText = Label(title, 19, true);
            titleText.Margin = new Thickness(0, 7, 0, 5);
            content.Children.Add(titleText);
            content.Children.Add(Label(description, 12));
            var footer = new DockPanel { Margin = new Thickness(0, 18, 0, 0), LastChildFill = false };
            var file = Label(destination, 11, true);
            file.FontFamily = new FontFamily("Consolas");
            DockPanel.SetDock(file, Dock.Left);
            footer.Children.Add(file);
            var stepCount = Label(status, 11);
            stepCount.HorizontalAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(stepCount, Dock.Right);
            footer.Children.Add(stepCount);
            content.Children.Add(footer);
            if (open is null)
            {
                return new Border
                {
                    Child = content,
                    Background = Brush("PanelBackgroundBrush"),
                    BorderBrush = Brush("PanelBorderBrush"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(18),
                    Margin = new Thickness(0, 0, 12, 12),
                    Opacity = 0.78,
                    ToolTip = $"{title} is planned for a future iteration."
                };
            }

            var button = new Button
            {
                Content = content,
                Background = Brush("PanelBackgroundBrush"),
                Foreground = Brush("PrimaryTextBrush"),
                BorderBrush = Brush("PanelBorderBrush"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18),
                Margin = new Thickness(0, 0, 12, 12),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = $"Open {title}"
            };
            button.Click += open;
            return button;
        }

        var cards = new UniformGrid { Columns = 2 };
        cards.Children.Add(WizardCard(
            "Add server + connection",
            "Network · Server creation",
            "Create a server from a template, configure its economy and access requirements, then connect it to an existing neighbour.",
            "network.json", "5 steps", (_, _) => OpenWizard("Server")));
        cards.Children.Add(WizardCard(
            "Add narrative event",
            "Narrative · Event creation",
            "Choose a triggering game fact, define filters and delivery behaviour, and compose the player-facing message with a live preview.",
            "narrative/events.json", "5 steps", (_, _) => OpenWizard("Event")));
        cards.Children.Add(WizardCard(
            "Add milestone",
            "Progression · Milestone creation",
            "Define a progression milestone, its completion conditions, rewards, and the capabilities or content it unlocks.",
            "progression.json", "Planned"));
        cards.Children.Add(WizardCard(
            "Add capability",
            "Progression · Capability creation",
            "Define a capability that gates commands or game interactions, including its identifier and acquisition requirements.",
            "progression.json", "Planned"));
        cards.Children.Add(WizardCard(
            "Add program",
            "Progression · Program creation",
            "Describe a purchasable program, its cost and requirements, and the gameplay effect it makes available.",
            "progression.json", "Planned"));
        cards.Children.Add(WizardCard(
            "Add activity",
            "Activities · Activity creation",
            "Create a facility, course, company, or crime activity and configure its availability, duration, and outcomes.",
            "activities.json", "Planned"));
        cards.Children.Add(WizardCard(
            "Add faction",
            "Factions · Faction creation",
            "Set up a faction with its identity, reputation progression, relationships, and augmentation offering.",
            "factions.json", "Planned"));
        cards.Children.Add(WizardCard(
            "Add augmentation",
            "Augmentations · Augmentation creation",
            "Define an augmentation, including its price, prerequisites, effects, and faction availability.",
            "augmentations.json", "Planned"));
        cards.Children.Add(WizardCard(
            "Add discovery",
            "Narrative · Discovery creation",
            "Create a discoverable piece of world information, its unlock conditions, and the content revealed to the player.",
            "narrative/discoveries.json", "Planned"));
        cards.Children.Add(WizardCard(
            "Add dialogue entry",
            "Narrative · Dialogue creation",
            "Author a dialogue entry with its topic, eligibility conditions, scenes, choices, and resulting facts.",
            "narrative/dialogue.json", "Planned"));
        cards.Children.Add(WizardCard(
            "Add narrative image",
            "Narrative · Image registration",
            "Register a narrative image and its content metadata so scenes can reference the correct asset.",
            "narrative/images.json", "Planned"));

        var introduction = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        introduction.Children.Add(Label("Choose a guided workflow", 16, true));
        introduction.Children.Add(Label("Wizards group multi-step creation flows in one place. More workflows can be added here without expanding the main navigation.", 12));

        return BuildPage("Creation tools", "Wizards",
            "Guided workflows for creating and configuring content.",
            introduction, cards);
    }

    private void OpenWizard(string wizard)
    {
        PageHost.Content = wizard switch
        {
            "Server" => BuildServerWizard(),
            "Event" => BuildEventWizard(),
            _ => BuildWizardsPage()
        };
        PageHost.Visibility = Visibility.Visible;
        WorkspaceSurface.Visibility = Visibility.Collapsed;
        SurfaceLabel.Text = "  /  WIZARDS";
    }

    private Button BuildWizardBackButton()
    {
        var back = new Button
        {
            Content = "← All wizards",
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 0, 0, 12),
            Background = Brush("WindowBackgroundBrush"),
            Foreground = Brush("AccentBrush"),
            BorderBrush = Brush("PanelBorderBrush"),
            BorderThickness = new Thickness(1)
        };
        back.Click += (_, _) => PageHost.Content = BuildWizardsPage();
        return back;
    }

    private UIElement BuildServerWizard()
    {
        var template = new ComboBox
        {
            ItemsSource = new[] { "Clone harbor", "Standard server", "High-security server" },
            SelectedIndex = 0,
            Padding = new Thickness(8)
        };
        var hostname = new TextBox
        {
            Text = "tidelane-exchange",
            Padding = new Thickness(8),
            FontFamily = new FontFamily("Consolas")
        };
        var maxMoney = new TextBox { Text = "625000", Padding = new Thickness(8) };
        var difficulty = new TextBox { Text = "13", Padding = new Thickness(8) };
        var requiredLevel = new TextBox { Text = "26", Padding = new Thickness(8) };
        var ram = new TextBox { Text = "16", Padding = new Thickness(8) };
        var ports = new TextBox { Text = "http, sql, ssh", Padding = new Thickness(8) };
        var requiredPorts = new TextBox { Text = "2", Padding = new Thickness(8) };
        var neighbour = new ComboBox
        {
            ItemsSource = new[] { "harbor", "joesguns", "ledgerline", "n00dles" },
            SelectedIndex = 0,
            Padding = new Thickness(8)
        };

        StackPanel Field(string caption, UIElement control)
        {
            var field = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            field.Children.Add(Label(caption, 10, true));
            if (control is FrameworkElement element)
            {
                element.Margin = new Thickness(0, 6, 0, 0);
            }
            field.Children.Add(control);
            return field;
        }

        var stepPanels = new List<UIElement>();
        var templateStep = new StackPanel();
        templateStep.Children.Add(Label("Choose a starting point", 16, true));
        templateStep.Children.Add(Label("Clone a shipped server to inherit sensible defaults, or start from a purpose-built template.", 12));
        templateStep.Children.Add(Field("SERVER TEMPLATE", template));
        templateStep.Children.Add(Label("Cloning copies the configuration as a starting point; the new server receives its own hostname and connections.", 12));
        stepPanels.Add(Panel(templateStep));

        var identityStep = new StackPanel();
        identityStep.Children.Add(Label("Give the server a unique identity", 16, true));
        identityStep.Children.Add(Label("Use a lowercase hostname slug. It becomes the server id referenced by connections and game commands.", 12));
        identityStep.Children.Add(Field("HOSTNAME", hostname));
        identityStep.Children.Add(Label("Example: tidelane-exchange", 11));
        stepPanels.Add(Panel(identityStep));

        var tuningStep = new StackPanel();
        tuningStep.Children.Add(Label("Configure economy and access difficulty", 16, true));
        tuningStep.Children.Add(Label("These values determine the server's reward ceiling and the level of access required to compromise it.", 12));
        tuningStep.Children.Add(Field("MAX MONEY", maxMoney));
        tuningStep.Children.Add(Field("DIFFICULTY", difficulty));
        tuningStep.Children.Add(Field("REQUIRED HACKING LEVEL", requiredLevel));
        tuningStep.Children.Add(Field("RAM (GB)", ram));
        tuningStep.Children.Add(Field("AVAILABLE PORTS (comma-separated)", ports));
        tuningStep.Children.Add(Field("REQUIRED PORTS", requiredPorts));
        tuningStep.Children.Add(Label("Required ports must not exceed the number of available ports.", 11));
        stepPanels.Add(Panel(tuningStep));

        var wiringStep = new StackPanel();
        wiringStep.Children.Add(Label("Connect the new server to the network", 16, true));
        wiringStep.Children.Add(Label("Choose an existing neighbour. The wizard adds the server and a connection to network.json.", 12));
        wiringStep.Children.Add(Field("CONNECT FROM", neighbour));
        wiringStep.Children.Add(Label("The preview shows the new edge and the server's position in the network.", 12));
        stepPanels.Add(Panel(wiringStep));

        var reviewStep = new StackPanel();
        reviewStep.Children.Add(Label("Review the proposed server", 16, true));
        reviewStep.Children.Add(Label("Check the generated values and connection before staging this item in the working copy.", 12));
        var reviewSummary = Label("", 13);
        reviewSummary.FontFamily = new FontFamily("Consolas");
        reviewStep.Children.Add(reviewSummary);
        reviewStep.Children.Add(Label("This UI prototype does not stage or write files.", 11));
        stepPanels.Add(Panel(reviewStep));

        var stepNames = new[] { "1  Template", "2  Identity", "3  Tuning", "4  Wiring", "5  Review" };
        var stepper = new UniformGrid { Columns = 5, Margin = new Thickness(0, 0, 0, 14) };
        var stepButtons = new List<Button>();
        var contentColumn = new Grid();
        for (var i = 0; i < stepPanels.Count; i++)
        {
            var panel = stepPanels[i];
            panel.Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
            contentColumn.Children.Add(panel);
            var stepButton = new Button
            {
                Content = stepNames[i],
                Tag = i,
                Padding = new Thickness(8, 7, 8, 7),
                Margin = new Thickness(0, 0, 5, 0),
                Foreground = Brush("SecondaryTextBrush"),
                Background = Brush("WindowBackgroundBrush"),
                BorderBrush = Brush("PanelBorderBrush")
            };
            stepButtons.Add(stepButton);
            stepper.Children.Add(stepButton);
        }

        var previewHostname = Label("", 16, true);
        previewHostname.FontFamily = new FontFamily("Consolas");
        var previewConnection = Label("", 13, true);
        previewConnection.Foreground = Brush("AccentBrush");
        var previewDetails = Label("", 12);
        previewDetails.FontFamily = new FontFamily("Consolas");
        var preview = new StackPanel();
        preview.Children.Add(Label("NETWORK PREVIEW", 10, true));
        preview.Children.Add(Label("Representative network placement", 11));
        preview.Children.Add(previewConnection);
        preview.Children.Add(previewHostname);
        preview.Children.Add(previewDetails);
        preview.Children.Add(Label("Draft destination: network.json", 11));

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
        Grid.SetColumn(contentColumn, 0);
        var previewPanel = Panel(preview);
        Grid.SetColumn(previewPanel, 1);
        body.Children.Add(contentColumn);
        body.Children.Add(previewPanel);

        var stepStatus = Label("Step 1 of 5 · Choose a template", 11);
        stepStatus.VerticalAlignment = VerticalAlignment.Center;
        var previous = new Button { Content = "← Previous", Padding = new Thickness(12, 7, 12, 7), IsEnabled = false };
        var next = new Button { Content = "Next →", Padding = new Thickness(12, 7, 12, 7) };
        var navigation = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(stepStatus, Dock.Left);
        navigation.Children.Add(stepStatus);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        actions.Children.Add(previous);
        actions.Children.Add(next);
        DockPanel.SetDock(actions, Dock.Right);
        navigation.Children.Add(actions);

        var currentStep = 0;
        void UpdatePreview()
        {
            var host = string.IsNullOrWhiteSpace(hostname.Text) ? "(hostname required)" : hostname.Text.Trim();
            var from = neighbour.SelectedItem?.ToString() ?? "harbor";
            previewConnection.Text = $"{from}  ─────▶  {host}";
            previewHostname.Text = host;
            previewDetails.Text = $"Template: {template.SelectedItem}\nMoney: ${maxMoney.Text}\nDifficulty: {difficulty.Text}\nRequired level: {requiredLevel.Text}\nRAM: {ram.Text} GB\nPorts: {ports.Text}\nRequired ports: {requiredPorts.Text}";
            reviewSummary.Text = $"hostname       {host}\ntemplate       {template.SelectedItem}\nmax money      ${maxMoney.Text}\ndifficulty     {difficulty.Text}\nrequired level {requiredLevel.Text}\nRAM            {ram.Text} GB\nports          {ports.Text}\nrequired ports {requiredPorts.Text}\nconnection     {from} → {host}\nfile           network.json";
        }

        void ShowStep(int index)
        {
            currentStep = Math.Clamp(index, 0, stepPanels.Count - 1);
            for (var i = 0; i < stepPanels.Count; i++)
            {
                stepPanels[i].Visibility = i == currentStep ? Visibility.Visible : Visibility.Collapsed;
                stepButtons[i].Foreground = Brush(i == currentStep ? "AccentBrush" : "SecondaryTextBrush");
                stepButtons[i].FontWeight = i == currentStep ? FontWeights.SemiBold : FontWeights.Normal;
            }
            previous.IsEnabled = currentStep > 0;
            next.IsEnabled = currentStep < stepPanels.Count - 1;
            stepStatus.Text = $"Step {currentStep + 1} of 5 · {stepNames[currentStep][3..]}";
            UpdatePreview();
        }

        previous.Click += (_, _) => ShowStep(currentStep - 1);
        next.Click += (_, _) => ShowStep(currentStep + 1);
        for (var i = 0; i < stepButtons.Count; i++)
        {
            var stepIndex = i;
            stepButtons[i].Click += (_, _) => ShowStep(stepIndex);
        }
        hostname.TextChanged += (_, _) => UpdatePreview();
        maxMoney.TextChanged += (_, _) => UpdatePreview();
        difficulty.TextChanged += (_, _) => UpdatePreview();
        requiredLevel.TextChanged += (_, _) => UpdatePreview();
        ram.TextChanged += (_, _) => UpdatePreview();
        ports.TextChanged += (_, _) => UpdatePreview();
        requiredPorts.TextChanged += (_, _) => UpdatePreview();
        template.SelectionChanged += (_, _) => UpdatePreview();
        neighbour.SelectionChanged += (_, _) => UpdatePreview();
        UpdatePreview();

        var wizard = new StackPanel();
        wizard.Children.Add(BuildWizardBackButton());
        wizard.Children.Add(stepper);
        wizard.Children.Add(body);
        wizard.Children.Add(navigation);
        return BuildPage("Network · Server creation", "Add server + connection",
            "A guided five-step flow for defining a server, tuning its properties and connecting it to the existing network. Values and preview are representative; no files are written.",
            wizard);
    }

    private UIElement BuildEventWizard()
    {
        var eventId = new TextBox
        {
            Text = "system.tidelane-first-hack",
            Padding = new Thickness(8),
            FontFamily = new FontFamily("Consolas")
        };
        var trigger = new ComboBox
        {
            ItemsSource = new[]
            {
                "server.hack-completed",
                "server.root-access-gained",
                "network.servers-discovered"
            },
            SelectedIndex = 0,
            Padding = new Thickness(8)
        };
        var filters = new TextBox
        {
            Text = "succeeded = true\ntargetHostname = tidelane-exchange",
            AcceptsReturn = true,
            Height = 90,
            Padding = new Thickness(8),
            FontFamily = new FontFamily("Consolas"),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var delivery = new ComboBox
        {
            ItemsSource = new[] { "Run once per matching fact", "Run every time the fact matches" },
            SelectedIndex = 0,
            Padding = new Thickness(8)
        };
        var message = new TextBox
        {
            Text = "First access to {hostname} transferred {moneyTransferred}.",
            AcceptsReturn = true,
            Height = 120,
            Padding = new Thickness(8),
            FontFamily = new FontFamily("Consolas"),
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };

        StackPanel Field(string caption, UIElement control)
        {
            var field = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            field.Children.Add(Label(caption, 10, true));
            if (control is FrameworkElement element)
            {
                element.Margin = new Thickness(0, 6, 0, 0);
            }
            field.Children.Add(control);
            return field;
        }

        var steps = new List<UIElement>();

        var identity = new StackPanel();
        identity.Children.Add(Label("Identify the narrative event", 16, true));
        identity.Children.Add(Label("Use a stable id that describes the event's role in the story. It is referenced by the content manifest and other narrative data.", 12));
        identity.Children.Add(Field("EVENT ID", eventId));
        identity.Children.Add(Label("Example: system.tidelane-first-hack", 11));
        steps.Add(Panel(identity));

        var triggerStep = new StackPanel();
        triggerStep.Children.Add(Label("Choose the fact that triggers this event", 16, true));
        triggerStep.Children.Add(Label("The event listens for a game fact. The available payload fields depend on the selected fact type.", 12));
        triggerStep.Children.Add(Field("TRIGGER FACT", trigger));
        var payloadHint = Label("Available payload: hostname · targetHostname · moneyTransferred · succeeded", 11);
        triggerStep.Children.Add(payloadHint);
        steps.Add(Panel(triggerStep));

        var filterStep = new StackPanel();
        filterStep.Children.Add(Label("Narrow down when the event should run", 16, true));
        filterStep.Children.Add(Label("Filters are evaluated against the selected fact payload. Leave the filter empty to accept every occurrence.", 12));
        filterStep.Children.Add(Field("FILTER EXPRESSIONS", filters));
        filterStep.Children.Add(Label("Example: succeeded = true and targetHostname = tidelane-exchange", 11));
        steps.Add(Panel(filterStep));

        var deliveryStep = new StackPanel();
        deliveryStep.Children.Add(Label("Configure event delivery", 16, true));
        deliveryStep.Children.Add(Label("Choose whether the event is a one-time story beat or can be delivered for every matching fact.", 12));
        deliveryStep.Children.Add(Field("DELIVERY POLICY", delivery));
        deliveryStep.Children.Add(Label("Delivery is shown here as authored metadata; runtime scheduling is outside this UI prototype.", 11));
        steps.Add(Panel(deliveryStep));

        var messageStep = new StackPanel();
        messageStep.Children.Add(Label("Write the player-facing message", 16, true));
        messageStep.Children.Add(Label("Use placeholders supplied by the trigger fact. The preview resolves known fields and flags unknown ones.", 12));
        messageStep.Children.Add(Field("MESSAGE TEMPLATE", message));
        var review = Label("", 12);
        review.FontFamily = new FontFamily("Consolas");
        messageStep.Children.Add(Label("EVENT SUMMARY", 10, true));
        messageStep.Children.Add(review);
        steps.Add(Panel(messageStep));

        var stepNames = new[] { "1  Identity", "2  Trigger", "3  Filters", "4  Delivery", "5  Message" };
        var stepper = new UniformGrid { Columns = 5, Margin = new Thickness(0, 0, 0, 14) };
        var stepButtons = new List<Button>();
        var stepContent = new Grid();
        for (var i = 0; i < steps.Count; i++)
        {
            steps[i].Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
            stepContent.Children.Add(steps[i]);
            var button = new Button
            {
                Content = stepNames[i],
                Padding = new Thickness(8, 7, 8, 7),
                Margin = new Thickness(0, 0, 5, 0),
                Foreground = Brush("SecondaryTextBrush"),
                Background = Brush("WindowBackgroundBrush"),
                BorderBrush = Brush("PanelBorderBrush")
            };
            stepButtons.Add(button);
            stepper.Children.Add(button);
        }

        var terminal = Label("", 14);
        terminal.FontFamily = new FontFamily("Consolas");
        var validation = Label("", 11);
        var previewPanelContent = new StackPanel();
        previewPanelContent.Children.Add(Label("LIVE TERMINAL PREVIEW", 10, true));
        previewPanelContent.Children.Add(Label("nullbyte@tidelane-exchange:~$", 11));
        previewPanelContent.Children.Add(terminal);
        previewPanelContent.Children.Add(validation);
        previewPanelContent.Children.Add(Label("FACT PAYLOAD", 10, true));
        previewPanelContent.Children.Add(Label("hostname = tidelane-exchange\ntargetHostname = tidelane-exchange\nmoneyTransferred = 625000\nsucceeded = true", 11));
        previewPanelContent.Children.Add(Label("Draft destination: narrative/events.json", 11));

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });
        Grid.SetColumn(stepContent, 0);
        var previewPanel = Panel(previewPanelContent);
        Grid.SetColumn(previewPanel, 1);
        body.Children.Add(stepContent);
        body.Children.Add(previewPanel);

        var status = Label("Step 1 of 5 · Identity", 11);
        status.VerticalAlignment = VerticalAlignment.Center;
        var previous = new Button { Content = "← Previous", Padding = new Thickness(12, 7, 12, 7), IsEnabled = false };
        var next = new Button { Content = "Next →", Padding = new Thickness(12, 7, 12, 7) };
        var navigation = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(status, Dock.Left);
        navigation.Children.Add(status);
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(previous);
        actions.Children.Add(next);
        DockPanel.SetDock(actions, Dock.Right);
        navigation.Children.Add(actions);

        var currentStep = 0;
        void UpdatePreview()
        {
            var known = trigger.SelectedIndex switch
            {
                1 => new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["hostname"] = "tidelane-exchange",
                    ["succeeded"] = "true"
                },
                2 => new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["hostnames"] = "n00dles, harbor, ledgerline"
                },
                _ => new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["hostname"] = "tidelane-exchange",
                    ["targetHostname"] = "tidelane-exchange",
                    ["moneyTransferred"] = "$625,000",
                    ["succeeded"] = "true"
                }
            };
            var unknown = new List<string>();
            var rendered = System.Text.RegularExpressions.Regex.Replace(
                message.Text,
                @"\{([^{}]+)\}",
                match =>
                {
                    var key = match.Groups[1].Value;
                    if (known.TryGetValue(key, out var value))
                    {
                        return value;
                    }
                    unknown.Add(key);
                    return match.Value;
                });
            terminal.Text = rendered;
            terminal.Foreground = Brush(unknown.Count == 0 ? "AccentBrush" : "DangerBrush");
            validation.Text = unknown.Count == 0
                ? "✓ All message placeholders are available in the selected fact payload."
                : $"✕ Unknown placeholder(s): {string.Join(", ", unknown.Distinct(StringComparer.Ordinal))}";
            validation.Foreground = Brush(unknown.Count == 0 ? "AccentBrush" : "DangerBrush");
            review.Text = $"id          {eventId.Text}\ntrigger     {trigger.SelectedItem}\nfilters     {filters.Text.Replace("\n", " ; ")}\ndelivery    {delivery.SelectedItem}\nmessage     {message.Text.Replace("\n", " ")}";
            payloadHint.Text = trigger.SelectedIndex switch
            {
                1 => "Available payload: hostname · succeeded",
                2 => "Available payload: hostnames",
                _ => "Available payload: hostname · targetHostname · moneyTransferred · succeeded"
            };
        }

        void ShowStep(int index)
        {
            currentStep = Math.Clamp(index, 0, steps.Count - 1);
            for (var i = 0; i < steps.Count; i++)
            {
                steps[i].Visibility = i == currentStep ? Visibility.Visible : Visibility.Collapsed;
                stepButtons[i].Foreground = Brush(i == currentStep ? "AccentBrush" : "SecondaryTextBrush");
                stepButtons[i].FontWeight = i == currentStep ? FontWeights.SemiBold : FontWeights.Normal;
            }
            previous.IsEnabled = currentStep > 0;
            next.IsEnabled = currentStep < steps.Count - 1;
            status.Text = $"Step {currentStep + 1} of 5 · {stepNames[currentStep][3..]}";
            UpdatePreview();
        }

        previous.Click += (_, _) => ShowStep(currentStep - 1);
        next.Click += (_, _) => ShowStep(currentStep + 1);
        for (var i = 0; i < stepButtons.Count; i++)
        {
            var stepIndex = i;
            stepButtons[i].Click += (_, _) => ShowStep(stepIndex);
        }
        eventId.TextChanged += (_, _) => UpdatePreview();
        trigger.SelectionChanged += (_, _) => UpdatePreview();
        filters.TextChanged += (_, _) => UpdatePreview();
        delivery.SelectionChanged += (_, _) => UpdatePreview();
        message.TextChanged += (_, _) => UpdatePreview();
        UpdatePreview();

        var wizard = new StackPanel();
        wizard.Children.Add(BuildWizardBackButton());
        wizard.Children.Add(stepper);
        wizard.Children.Add(body);
        wizard.Children.Add(navigation);
        return BuildPage("Narrative · Event creation", "Add narrative event",
            "A guided five-step flow for defining a fact-triggered narrative event, filtering its conditions, choosing delivery and authoring its message. Values and preview are representative; no files are written.",
            wizard);
    }

    private UIElement BuildOverviewPage()
    {
        Border StatCard(string value, string caption, string note, string statusKey = "AccentBrush")
        {
            var content = new StackPanel();
            content.Children.Add(Label(value, 28, true));
            var noteText = Label(note, 11);
            noteText.Foreground = Brush(statusKey);
            content.Children.Add(noteText);
            var card = new StackPanel();
            var heading = Label(caption, 14, true);
            heading.Margin = new Thickness(0, 0, 0, 7);
            card.Children.Add(heading);
            var surface = Panel(content);
            surface.Margin = new Thickness(0, 0, 10, 0);
            card.Children.Add(surface);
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
        coverage.Children.Add(Panel(CoverageItem("✓ PASS", "Server network reachability", "tidelane-exchange is connected through harbor; all shipped servers are reachable.", "AccentBrush"));
        coverage.Children.Add(Panel(CoverageItem("⚠ WARNING", "Authored-only capability", "market.inspect is granted by the new milestone, but no Core command consumes it yet.", "WarningBrush"));
        coverage.Children.Add(Panel(CoverageItem("⚠ WARNING", "Milestones granting no capabilities", "Five shipped milestones intentionally grant an empty list; review and acknowledge on Publish.", "WarningBrush"));
        coverage.Children.Add(Panel(CoverageItem("✓ PASS", "References and identifiers", "Representative draft IDs are unique and the shown references resolve.", "AccentBrush"));
        coverage.Children.Add(Panel(CoverageItem("ⓘ INFO", "Manifest coverage", "All manifest entries are represented. activities, balance, factions and augmentations remain read-only.", "SecondaryTextBrush"));

        var chain = new StackPanel();
        chain.Children.Add(Label("THE CURRENT CONTENT BEAT", 10, true));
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

    private UIElement BuildPublishPage()
    {
        Border FileCard(string file, string status, string summary, string detail, string brushKey)
        {
            var card = new StackPanel();
            var header = new DockPanel();
            var statusText = Label(status, 11, true);
            statusText.Foreground = Brush(brushKey);
            DockPanel.SetDock(statusText, Dock.Right);
            header.Children.Add(statusText);
            header.Children.Add(Label(file, 14, true));
            header.Margin = new Thickness(0, 0, 0, 7);
            card.Children.Add(header);
            var details = new StackPanel();
            details.Children.Add(Label(summary, 12));
            details.Children.Add(Label(detail, 11));
            var surface = Panel(details);
            surface.Margin = new Thickness(0, 0, 10, 0);
            card.Children.Add(surface);
            return card;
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
        var acknowledgeCapability = new CheckBox
        {
            Content = "Acknowledge: market.inspect is authored-only until Core wires a command",
            Margin = new Thickness(0, 5, 0, 5),
            Foreground = Brush("PrimaryTextBrush")
        };
        var acknowledgeEmptyGrants = new CheckBox
        {
            Content = "Acknowledge: five shipped milestones intentionally grant no capabilities",
            Margin = new Thickness(0, 5, 0, 5),
            Foreground = Brush("PrimaryTextBrush")
        };
        var gateStatus = Label("BLOCKED · 1 error and 2 unacknowledged warnings", 12, true);
        gateStatus.Foreground = Brush("DangerBrush");
        var simulatePublish = new Button
        {
            Content = "Simulate publish eligible files",
            Padding = new Thickness(14, 8, 14, 8),
            IsEnabled = false,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        var result = Label("No files have been written. This page is a visual prototype.", 11);
        result.Foreground = Brush("SecondaryTextBrush");

        void UpdateGate()
        {
            var hasError = !fixFault.IsChecked.GetValueOrDefault();
            var warningsAcknowledged = acknowledgeCapability.IsChecked.GetValueOrDefault()
                && acknowledgeEmptyGrants.IsChecked.GetValueOrDefault();
            simulatePublish.IsEnabled = !hasError && warningsAcknowledged;
            if (hasError)
            {
                gateStatus.Text = "BLOCKED · 1 error in narrative/events.json";
                gateStatus.Foreground = Brush("DangerBrush");
            }
            else if (!warningsAcknowledged)
            {
                gateStatus.Text = "READY WITH WARNINGS · acknowledge both warnings to continue";
                gateStatus.Foreground = Brush("WarningBrush");
            }
            else
            {
                gateStatus.Text = "READY · all errors resolved and warnings acknowledged";
                gateStatus.Foreground = Brush("AccentBrush");
            }
            result.Text = "No files have been written. This page is a visual prototype.";
        }

        fixFault.Checked += (_, _) => UpdateGate();
        fixFault.Unchecked += (_, _) => UpdateGate();
        acknowledgeCapability.Checked += (_, _) => UpdateGate();
        acknowledgeCapability.Unchecked += (_, _) => UpdateGate();
        acknowledgeEmptyGrants.Checked += (_, _) => UpdateGate();
        acknowledgeEmptyGrants.Unchecked += (_, _) => UpdateGate();
        simulatePublish.Click += (_, _) =>
        {
            result.Text = "Simulation complete: network.json, progression.json and narrative/events.json would be eligible. No files were written.";
            result.Foreground = Brush("AccentBrush");
        };

        var gateContent = new StackPanel();
        gateContent.Children.Add(Label("VALIDATION GATE", 10, true));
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
        destination.Children.Add(Label("PUBLISH TARGET", 10, true));
        destination.Children.Add(Label("Source Content/*.json · contentId nullbyte.default · v1.0.0", 12, true));
        destination.Children.Add(Label("manifest.json is never written. Build-output copies under bin/ are never publish targets.", 11));

        return BuildPage("Drafts & publish · shell-level", "Review changes before publishing",
            "Inspect the per-file diff and validation result. The real editor publishes each eligible dirty file atomically; this prototype only simulates the gate and never writes files.",
            fileCards, Section("Validation gate", gateContent), Section("Diff vs source content", diff), Section("Publish target", destination));
    }

    private sealed record OverviewFileRow(string File, string Contents, string Draft, string Health, string Scope);
    private sealed record DiffRow(string Change, string File, string Summary, string Gate);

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
            "Facilities" or "Courses" or "Companies" or "Crimes" => "activities.json · representative excerpt",
            "Balance settings" => "balance.json · configuration values",
            "Factions" => "factions.json · representative excerpt",
            "Augmentations" => "augmentations.json · representative excerpt",
            "Manifest" => "manifest.json · read-only content metadata",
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

    private bool drawerExpanded = true;

    private void DrawerToggle_Click(object sender, RoutedEventArgs e)
    {
        drawerExpanded = !drawerExpanded;
        DrawerGrid.Height = drawerExpanded ? 205 : 36;
        DrawerContent.Visibility = drawerExpanded ? Visibility.Visible : Visibility.Collapsed;
        DrawerToggleButton.Content = drawerExpanded ? "⌄" : "›";
        DrawerToggleButton.ToolTip = drawerExpanded ? "Collapse bottom panel" : "Expand bottom panel";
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
            ["Facilities"] = new()
            {
                Row("rothman-university", "university", "Experience ×1 · cost ×1", "✓ Valid", "Facility", json: """{ "name": "rothman-university", "kind": "university", "experienceMultiplier": 1, "costMultiplier": 1 }"""),
                Row("summit-university", "university", "Experience ×2 · cost ×3", "✓ Valid", "Facility", json: """{ "name": "summit-university", "kind": "university", "experienceMultiplier": 2, "costMultiplier": 3 }"""),
                Row("iron-gym", "gym", "Experience ×1 · cost ×1", "✓ Valid", "Facility", json: """{ "name": "iron-gym", "kind": "gym" }"""),
                Row("powerhouse-gym", "gym", "Experience ×2 · cost ×4", "✓ Valid", "Facility", json: """{ "name": "powerhouse-gym", "kind": "gym" }""")
            },
            ["Courses"] = new()
            {
                Row("computer-science", "university", "Hacking XP · 0.5/sec · Rothman only", "✓ Valid", "Course", json: """{ "name": "computer-science", "kind": "university", "costPerSecond": 0 }"""),
                Row("algorithms", "university", "Hacking XP · 2/sec · $40/sec", "✓ Valid", "Course", json: """{ "name": "algorithms", "costPerSecond": 40 }"""),
                Row("management", "university", "Charisma XP · 1/sec · $40/sec", "✓ Valid", "Course", json: """{ "name": "management", "costPerSecond": 40 }"""),
                Row("leadership", "university", "Charisma XP · 2/sec · $80/sec", "✓ Valid", "Course", json: """{ "name": "leadership", "costPerSecond": 80 }"""),
                Row("strength", "gym", "Strength XP · 1/sec · $30/sec", "✓ Valid", "Course", json: """{ "name": "strength", "kind": "gym" }"""),
                Row("defense", "gym", "Defense XP · 1/sec · $30/sec", "✓ Valid", "Course", json: """{ "name": "defense", "kind": "gym" }"""),
                Row("dexterity", "gym", "Dexterity XP · 1/sec · $30/sec", "✓ Valid", "Course", json: """{ "name": "dexterity", "kind": "gym" }"""),
                Row("agility", "gym", "Agility XP · 1/sec · $30/sec", "✓ Valid", "Course", json: """{ "name": "agility", "kind": "gym" }""")
            },
            ["Companies"] = new()
            {
                Row("pixelworks", "Software and security careers", "Company activities · ranks and reputation", "✓ Valid", "Company", json: """{ "name": "pixelworks", "careers": [ ... ] }"""),
                Row("ironclad-systems", "Corporate careers", "Company activities · ranks and reputation", "✓ Valid", "Company", json: """{ "name": "ironclad-systems", "careers": [ ... ] }"""),
                Row("meridian-dynamics", "Corporate careers", "Company activities · ranks and reputation", "✓ Valid", "Company", json: """{ "name": "meridian-dynamics", "careers": [ ... ] }""")
            },
            ["Crimes"] = new()
            {
                Row("shoplift", "Low-risk crime", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "shoplift" }"""),
                Row("rob-store", "Store robbery", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "rob-store" }"""),
                Row("mug", "Street crime", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "mug" }"""),
                Row("larceny", "Property crime", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "larceny" }"""),
                Row("deal-drugs", "Organized crime", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "deal-drugs" }"""),
                Row("grand-theft-auto", "High-risk crime", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "grand-theft-auto" }""")
            },
            ["Balance settings"] = new()
            {
                Row("hackChanceSkillFactor", "1.75", "Player hacking skill contribution to hack chance", "Configuration", "Balance setting", json: """{ "hackChanceSkillFactor": 1.75 }"""),
                Row("hackingChanceMultiplier", "1", "Global hacking success chance multiplier", "Configuration", "Balance setting", json: """{ "hackingChanceMultiplier": 1 }"""),
                Row("hackBalanceFactor", "240", "Divisor for money stolen per successful thread", "Configuration", "Balance setting", json: """{ "hackBalanceFactor": 240 }""")
            },
            ["Factions"] = new()
            {
                Row("ghostline", "Network operators", "Hacking · field work", "✓ Valid", "Faction", json: """{ "name": "ghostline", "requirements": { "hackingLevel": 50 } }"""),
                Row("nightwatch", "Network auditors", "Hacking · field work", "✓ Valid", "Faction", json: """{ "name": "nightwatch" }"""),
                Row("blackice-circle", "Blackice operators", "Hacking · field · security", "✓ Valid", "Faction", json: """{ "name": "blackice-circle" }"""),
                Row("null-order", "Null host adherents", "Hacking", "✓ Valid", "Faction", json: """{ "name": "null-order" }"""),
                Row("redline", "Couriers and breakers", "Field · security", "✓ Valid", "Faction", json: """{ "name": "redline" }"""),
                Row("ironclad-guild", "Ironclad Systems inner circle", "Hacking · field · security", "✓ Valid", "Faction", json: """{ "name": "ironclad-guild" }"""),
                Row("meridian-cartel", "Meridian Dynamics executives", "Hacking · field · security", "✓ Valid", "Faction", json: """{ "name": "meridian-cartel" }"""),
                Row("test-lab", "Research collective", "Hacking · field · security", "✓ Valid", "Faction", json: """{ "name": "test-lab" }""")
            },
            ["Augmentations"] = new()
            {
                Row("synaptic-bridge", "Hacking skill ×1.08", "$60,000 · 250 reputation", "✓ Valid", "Augmentation", json: """{ "name": "synaptic-bridge", "basePrice": 60000, "effects": { "hackingSkill": 1.08 } }"""),
                Row("neural-overclock", "Hacking speed ×1.05 · chance ×1.10", "$90,000 · 400 reputation", "✓ Valid", "Augmentation", json: """{ "name": "neural-overclock", "basePrice": 90000 }"""),
                Row("cache-optimizer", "Hacking money ×1.10", "$120,000 · 600 reputation", "✓ Valid", "Augmentation", json: """{ "name": "cache-optimizer", "basePrice": 120000 }"""),
                Row("wetware-compiler", "Hacking experience ×1.20", "$150,000 · 800 reputation", "✓ Valid", "Augmentation", json: """{ "name": "wetware-compiler", "basePrice": 150000 }"""),
                Row("packet-sniffer", "Hacking chance ×1.12 · speed ×1.05", "$180,000 · 900 reputation", "✓ Valid", "Augmentation", json: """{ "name": "packet-sniffer", "basePrice": 180000 }""")
            },
            ["Manifest"] = new()
            {
                Row("nullbyte.default", "Content package", "Version 1.0.0 · format 1", "Read-only", "Manifest", json: """{ "formatVersion": 1, "contentId": "nullbyte.default", "contentVersion": "1.0.0" }""")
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

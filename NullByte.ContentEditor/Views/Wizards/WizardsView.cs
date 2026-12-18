using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.ComponentModel;
using NullByte.ContentEditor.ViewModels.Wizards;

namespace NullByte.ContentEditor.Views.Wizards;

public sealed class WizardsView : UserControl
{
    public WizardsView()
    {
        DataContextChanged += OnDataContextChanged;
        Content = BuildWizardsPage();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is WizardsViewModel previous)
            previous.PropertyChanged -= OnWizardViewModelPropertyChanged;

        if (e.NewValue is WizardsViewModel current)
        {
            current.PropertyChanged += OnWizardViewModelPropertyChanged;
            RenderWizard(current.CurrentWizard);
        }
    }

    private void OnWizardViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WizardsViewModel.CurrentWizard) && sender is WizardsViewModel viewModel)
            RenderWizard(viewModel.CurrentWizard);
    }

    private void RenderWizard(string? wizard)
    {
        Content = wizard switch
        {
            "Server" => BuildServerWizard(),
            "Event" => BuildEventWizard(),
            _ => BuildWizardsPage()
        };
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
        if (DataContext is WizardsViewModel viewModel)
            viewModel.OpenWizardCommand.Execute(wizard);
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
        back.Click += (_, _) =>
        {
            if (DataContext is WizardsViewModel viewModel)
                viewModel.ReturnToDirectoryCommand.Execute(null);
        };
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

        var viewModel = ((WizardsViewModel)DataContext).Server;
        template.SetBinding(ComboBox.ItemsSourceProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.Templates)) { Source = viewModel });
        template.SetBinding(ComboBox.SelectedItemProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.Template)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay });
        hostname.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.Hostname)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        maxMoney.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.MaxMoney)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        difficulty.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.Difficulty)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        requiredLevel.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.RequiredLevel)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        ram.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.Ram)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        ports.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.Ports)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        requiredPorts.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.RequiredPorts)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        neighbour.SetBinding(ComboBox.ItemsSourceProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.Neighbours)) { Source = viewModel });
        neighbour.SetBinding(ComboBox.SelectedItemProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.Neighbour)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay });
        previewHostname.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.PreviewHostname)) { Source = viewModel });
        previewConnection.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.PreviewConnection)) { Source = viewModel });
        previewDetails.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.PreviewDetails)) { Source = viewModel });
        reviewSummary.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.ReviewSummary)) { Source = viewModel });
        stepStatus.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.StepStatus)) { Source = viewModel });
        previous.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.CanGoPrevious)) { Source = viewModel });
        next.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding(nameof(ServerWizardViewModel.CanGoNext)) { Source = viewModel });
        previous.Click += (_, _) => viewModel.PreviousStepCommand.Execute(null);
        next.Click += (_, _) => viewModel.NextStepCommand.Execute(null);
        for (var i = 0; i < stepButtons.Count; i++)
        {
            var stepIndex = i;
            stepButtons[i].Click += (_, _) => viewModel.GoToStepCommand.Execute(stepIndex);
        }
        void UpdateStepPresentation()
        {
            for (var i = 0; i < stepPanels.Count; i++)
            {
                stepPanels[i].Visibility = i == viewModel.CurrentStep ? Visibility.Visible : Visibility.Collapsed;
                stepButtons[i].Foreground = Brush(i == viewModel.CurrentStep ? "AccentBrush" : "SecondaryTextBrush");
                stepButtons[i].FontWeight = i == viewModel.CurrentStep ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ServerWizardViewModel.CurrentStep))
                UpdateStepPresentation();
        };
        UpdateStepPresentation();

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

        var viewModel = ((WizardsViewModel)DataContext).Event;
        eventId.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.EventId)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        trigger.SetBinding(ComboBox.ItemsSourceProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.Triggers)) { Source = viewModel });
        trigger.SetBinding(ComboBox.SelectedItemProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.Trigger)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay });
        filters.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.Filters)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        delivery.SetBinding(ComboBox.ItemsSourceProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.DeliveryOptions)) { Source = viewModel });
        delivery.SetBinding(ComboBox.SelectedItemProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.Delivery)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay });
        message.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.Message)) { Source = viewModel, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        payloadHint.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.AvailablePayload)) { Source = viewModel });
        terminal.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.TerminalPreview)) { Source = viewModel });
        validation.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.ValidationMessage)) { Source = viewModel });
        review.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.ReviewSummary)) { Source = viewModel });
        status.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.StepStatus)) { Source = viewModel });
        previous.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.CanGoPrevious)) { Source = viewModel });
        next.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding(nameof(EventWizardViewModel.CanGoNext)) { Source = viewModel });
        previous.Click += (_, _) => viewModel.PreviousStepCommand.Execute(null);
        next.Click += (_, _) => viewModel.NextStepCommand.Execute(null);
        for (var i = 0; i < stepButtons.Count; i++)
        {
            var stepIndex = i;
            stepButtons[i].Click += (_, _) => viewModel.GoToStepCommand.Execute(stepIndex);
        }
        void UpdateStepPresentation()
        {
            for (var i = 0; i < steps.Count; i++)
            {
                steps[i].Visibility = i == viewModel.CurrentStep ? Visibility.Visible : Visibility.Collapsed;
                stepButtons[i].Foreground = Brush(i == viewModel.CurrentStep ? "AccentBrush" : "SecondaryTextBrush");
                stepButtons[i].FontWeight = i == viewModel.CurrentStep ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(EventWizardViewModel.CurrentStep))
                UpdateStepPresentation();
            if (args.PropertyName is nameof(EventWizardViewModel.HasValidPlaceholders) or nameof(EventWizardViewModel.TerminalPreview))
            {
                terminal.Foreground = Brush(viewModel.HasValidPlaceholders ? "AccentBrush" : "DangerBrush");
                validation.Foreground = Brush(viewModel.HasValidPlaceholders ? "AccentBrush" : "DangerBrush");
            }
        };
        UpdateStepPresentation();

        var wizard = new StackPanel();
        wizard.Children.Add(BuildWizardBackButton());
        wizard.Children.Add(stepper);
        wizard.Children.Add(body);
        wizard.Children.Add(navigation);
        return BuildPage("Narrative · Event creation", "Add narrative event",
            "A guided five-step flow for defining a fact-triggered narrative event, filtering its conditions, choosing delivery and authoring its message. Values and preview are representative; no files are written.",
            wizard);
    }


}

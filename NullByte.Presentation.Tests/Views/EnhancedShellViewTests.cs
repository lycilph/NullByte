using MahApps.Metro.IconPacks;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using NullByte.Presentation.Interfaces.Enhanced.Controls;
using NullByte.Presentation.Interfaces.Enhanced.Views;

namespace NullByte.Presentation.Tests.Views;

public sealed class EnhancedShellViewTests
{
    [Fact]
    public void LeftTabButtonStyle_WhenSelected_ShowsAccentBarAndSelectedStyling()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EnhancedShellView().WithTheme();
            var icon = new PackIconLucide
            {
                Style = (Style)view.FindResource("LeftTabIconStyle")
            };
            var button = new NavigationTabButton
            {
                Style = (Style)view.FindResource("LeftTabButtonStyle"),
                IsSelected = true,
                Content = icon
            };
            if (view.Content is Grid host)
                host.Children.Add(button);

            button.ApplyTemplate();
            button.Measure(new Size(200, 42));
            button.Arrange(new Rect(0, 0, 200, 42));
            button.UpdateLayout();
            FlushDispatcher();

            var root = (Grid)VisualTreeHelper.GetChild(button, 0);
            var bar = (Border)button.Template.FindName("SelectionBar", button);

            Assert.Equal(Visibility.Visible, bar.Visibility);
            Assert.IsType<LinearGradientBrush>(root.Background);
            Assert.Equal(FontWeights.Bold, button.FontWeight);
            Assert.Equal(Color.FromRgb(0xF2, 0xF8, 0xF4), Assert.IsType<SolidColorBrush>(button.Foreground).Color);
            Assert.Equal(Color.FromRgb(0x4A, 0xDE, 0x80), Assert.IsType<SolidColorBrush>(icon.Foreground).Color);
            Assert.Null(button.Template.FindName("FocusRing", button));

            button.IsSelected = false;
            FlushDispatcher();

            Assert.Equal(Visibility.Collapsed, bar.Visibility);
            Assert.Equal(FontWeights.Normal, button.FontWeight);
            Assert.Equal(Color.FromRgb(0x91, 0xA9, 0x9A), Assert.IsType<SolidColorBrush>(button.Foreground).Color);
            Assert.Equal(Color.FromRgb(0x91, 0xA9, 0x9A), Assert.IsType<SolidColorBrush>(icon.Foreground).Color);
        });
    }

    [Fact]
    public void EnhancedShellView_WhenHostThemeDictionarySwaps_FollowsNewPalette()
    {
        StaTestRunner.Run(() =>
        {
            var host = new Border();
            var theme = ThemeTestHelper.LoadTheme(ThemeTestHelper.EnhancedTheme);
            host.Resources.MergedDictionaries.Add(theme);
            var view = new EnhancedShellView();
            host.Child = view;
            host.Measure(new Size(1200, 800));
            host.Arrange(new Rect(0, 0, 1200, 800));
            FlushDispatcher();

            var root = Assert.IsType<Grid>(view.Content);
            Assert.Equal(
                Color.FromRgb(0x0D, 0x12, 0x10),
                Assert.IsType<SolidColorBrush>(root.Background).Color);

            host.Resources.MergedDictionaries[0] = ThemeTestHelper.LoadTheme(ThemeTestHelper.EnhancedLightTheme);
            FlushDispatcher();

            Assert.Equal(
                Color.FromRgb(0xF3, 0xF7, 0xF4),
                Assert.IsType<SolidColorBrush>(root.Background).Color);
        });
    }

    [Fact]
    public void Rail_AtMinimumWindowContentSize_FitsAllCategoriesWithoutScrolling()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EnhancedShellView().WithTheme();
            var host = new Grid { Width = 1200, Height = 760 };
            host.Children.Add(view);
            host.Measure(new Size(1200, 760));
            host.Arrange(new Rect(0, 0, 1200, 760));
            host.UpdateLayout();
            FlushDispatcher();

            var rail = Assert.IsType<ScrollViewer>(view.FindName("RailScrollViewer"));
            var footer = Assert.IsType<StackPanel>(view.FindName("RailFooter"));
            var settings = Assert.IsType<Border>(view.FindName("SettingsRailGroup"));
            var railBottom = rail.TransformToAncestor(view).Transform(new Point(0, 0)).Y + rail.ActualHeight;
            var footerTop = footer.TransformToAncestor(view).Transform(new Point(0, 0)).Y;
            var settingsBottom = settings.TransformToAncestor(view).Transform(new Point(0, 0)).Y + settings.ActualHeight;

            Assert.True(rail.ViewportHeight > 0);
            Assert.True(railBottom <= footerTop + 0.5, $"Rail bottom {railBottom:0.#} overlaps footer top {footerTop:0.#}.");
            Assert.True(settingsBottom <= view.ActualHeight + 0.5, $"Settings bottom {settingsBottom:0.#} exceeds view height {view.ActualHeight:0.#}.");
            Assert.True(
                rail.ExtentHeight <= rail.ViewportHeight,
                $"Rail needs {rail.ExtentHeight:0.#} px but only {rail.ViewportHeight:0.#} px is available.");
            Assert.Equal(0, rail.ScrollableHeight);
        });
    }

    [Fact]
    public void EnhancedTextBoxStyle_WhenApplied_UsesGreenSelectionBrush()
    {
        StaTestRunner.Run(() =>
        {
            var theme = ThemeTestHelper.LoadTheme(ThemeTestHelper.EnhancedTheme);
            var styles = (ResourceDictionary)System.Windows.Application.LoadComponent(
                new Uri("/NullByte;component/Interfaces/Enhanced/Resources/EnhancedStyles.xaml", UriKind.Relative));
            var host = new Border();
            host.Resources.MergedDictionaries.Add(theme);
            host.Resources.MergedDictionaries.Add(styles);
            var input = new TextBox
            {
                Style = (Style)host.FindResource("EnhancedTextBoxStyle")
            };
            host.Child = input;
            input.ApplyTemplate();
            input.Measure(new Size(200, 30));
            input.Arrange(new Rect(0, 0, 200, 30));
            input.UpdateLayout();
            FlushDispatcher();

            var selection = Assert.IsType<SolidColorBrush>(input.SelectionBrush);
            var caret = Assert.IsType<SolidColorBrush>(input.CaretBrush);

            Assert.Equal(Color.FromRgb(0x4A, 0xDE, 0x80), selection.Color);
            Assert.Equal(Color.FromRgb(0xE3, 0xEE, 0xE6), caret.Color);
        });
    }

    [Fact]
    public void SystemTab_BadgeBindsToNewDialogueEntryCountAndVisibility()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EnhancedShellView();
            var badge = Assert.IsType<Border>(view.FindName("SystemBadge"));
            var text = Assert.IsType<TextBlock>(badge.Child);

            Assert.Equal(
                "HasNewDialogueEntries",
                BindingOperations.GetBinding(badge, UIElement.VisibilityProperty)?.Path.Path);
            Assert.Equal(
                "NewDialogueEntryCount",
                BindingOperations.GetBinding(text, TextBlock.TextProperty)?.Path.Path);
        });
    }

    [Fact]
    public void Rail_GroupsTabsUnderCategoryHeaders()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EnhancedShellView();
            var expected = new (string GroupName, string Header, string[] Tabs)[]
            {
                ("CommandRailGroup", "COMMAND", ["Workspace", "Network Map", "Dark Web"]),
                ("ActivitiesRailGroup", "ACTIVITIES", ["Work", "Study", "Training", "Crime"]),
                ("InfrastructureRailGroup", "INFRASTRUCTURE", ["Botnet", "Cloud servers"]),
                ("ProgressionRailGroup", "PROGRESSION", ["Factions", "Augmentations"]),
                ("SystemRailGroup", "SYSTEM", ["System", "Editor"])
            };

            foreach (var (groupName, header, tabs) in expected)
            {
                var group = Assert.IsType<StackPanel>(view.FindName(groupName));
                var heading = Assert.IsType<TextBlock>(group.Children[0]);
                Assert.Equal(header, heading.Text);
                Assert.Same(view.FindResource("LeftRailGroupHeaderStyle"), heading.Style);
                Assert.Equal(
                    tabs,
                    group.Children.OfType<NavigationTabButton>()
                        .Select(button => button.Content switch
                        {
                            StackPanel panel => Assert.IsType<TextBlock>(panel.Children[^1]).Text,
                            Grid grid => Assert.Single(grid.Children.OfType<TextBlock>()).Text,
                            _ => throw new InvalidOperationException("Unexpected tab content.")
                        })
                        .ToArray());
            }

            foreach (var groupName in new[] { "ActivitiesRailGroup", "ProgressionRailGroup" })
            {
                var group = Assert.IsType<StackPanel>(view.FindName(groupName));
                Assert.Equal(
                    groupName == "ActivitiesRailGroup" ? "IsActivitiesGroupVisible" : "IsProgressionGroupVisible",
                    BindingOperations.GetBinding(group, UIElement.VisibilityProperty)?.Path.Path);
            }
        });
    }

    [Fact]
    public void DarkWebTabAndHost_AreWiredIntoShell()
    {
        StaTestRunner.Run(() =>
        {
            var view = new EnhancedShellView();
            var darkWebTab = Assert.IsType<NavigationTabButton>(view.FindName("DarkWebTab"));
            var tabBindings = BindingOperations.GetBinding(darkWebTab, NavigationTabButton.CommandProperty);
            Assert.Equal("ShowDarkWebCommand", tabBindings?.Path.Path);
            Assert.Equal(
                "IsDarkWebPage",
                BindingOperations.GetBinding(darkWebTab, NavigationTabButton.IsSelectedProperty)?.Path.Path);
            var tabContent = Assert.IsType<StackPanel>(darkWebTab.Content);
            var icon = Assert.IsType<PackIconLucide>(tabContent.Children[0]);
            Assert.Equal(PackIconLucideKind.VenetianMask, icon.Kind);
            Assert.Equal("Dark Web", Assert.IsType<TextBlock>(tabContent.Children[1]).Text);
            var navPanel = Assert.IsType<StackPanel>(VisualTreeHelper.GetParent(darkWebTab));
            Assert.Equal("CommandRailGroup", navPanel.Name);
            Assert.Equal(3, navPanel.Children.IndexOf(darkWebTab));

            var host = Assert.IsType<Grid>(view.FindName("DarkWebPageHost"));
            Assert.Equal(
                "IsDarkWebPage",
                BindingOperations.GetBinding(host, UIElement.VisibilityProperty)?.Path.Path);
            var page = Assert.IsType<NullByte.Presentation.Interfaces.Enhanced.Views.DarkWeb.DarkWebPageView>(host.Children[0]);
            Assert.Equal(
                "DarkWeb",
                BindingOperations.GetBinding(page, FrameworkElement.DataContextProperty)?.Path.Path);
        });
    }

    private static void FlushDispatcher() =>
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
}

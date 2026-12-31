using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.DarkWeb;
using NullByte.Presentation.Interfaces.Enhanced.Views.DarkWeb;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

public sealed class DarkWebPageViewTests
{
    private static ProgramOfferQueryResult Offer(
        string id,
        string name,
        decimal price,
        ProgramCategory category,
        string tagline,
        bool isOwned = false) =>
        new(
            id,
            name,
            $"Effect for {name}.",
            tagline,
            category,
            price,
            [new GrantUnlockEffect(UnlockIds.ActionNuke)],
            isOwned,
            isOwned ? ProgramAvailability.AlreadyOwned : ProgramAvailability.Available);

    private static ProgramCatalogQueryResult Catalog() => new(
        [
            Offer("sqlinject", "SQLInject", 1500000m, ProgramCategory.PortOpener, "Poison the database."),
            Offer("brutessh", "BruteSSH", 1000m, ProgramCategory.PortOpener, "Force the front door.", true),
            Offer("network-map", "Network Map Software", 500m, ProgramCategory.Network, "See the whole board.", true),
            Offer("nuke", "NUKE", 100m, ProgramCategory.Root, "One key. Every door."),
            Offer("ftpcrack", "FTPCrack", 10000m, ProgramCategory.PortOpener, "Break the file vault."),
            Offer("relaysmtp", "relaySMTP", 50000m, ProgramCategory.PortOpener, "Bounce the mail relay."),
            Offer("httpworm", "HTTPWorm", 250000m, ProgramCategory.PortOpener, "Crawl every web port.")
        ]);

    private static GameView View(decimal money) =>
        FakeGame.CreateView(
            player: new PlayerView(money, "home", "home", string.Empty, 1, 0d),
            unlocked: [UnlockIds.HostControls]);

    private static (FakeGame Game, DarkWebPageViewModel Page, List<IDisposable> Disposables) Create(
        Func<ProgramCatalogQueryResult>? catalog = null,
        decimal money = 4000m)
    {
        var resolvedCatalog = catalog ?? Catalog;
        var game = new FakeGame
        {
            QueryHandler = query => query is GetProgramCatalogQuery
                ? resolvedCatalog()
                : throw new NotSupportedException(query.GetType().Name)
        };
        game.Publish(View(money));
        var session = new GameSession(game);
        var page = new DarkWebPageViewModel(session, new ImmediateDispatcher());
        page.ActivateAsync().GetAwaiter().GetResult();
        return (game, page, [page, session]);
    }

    private static void Layout(FrameworkElement host)
    {
        host.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    }

    private static T FindByName<T>(DependencyObject parent, string name)
        where T : FrameworkElement
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match && match.Name == name)
                return match;
            try
            {
                return FindByName<T>(child, name);
            }
            catch (InvalidOperationException)
            {
            }
        }
        throw new InvalidOperationException($"No {typeof(T).Name} named '{name}' was found.");
    }

    private static T FindVisualChild<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
                return match;
            try
            {
                return FindVisualChild<T>(child);
            }
            catch (InvalidOperationException)
            {
            }
        }
        throw new InvalidOperationException($"No visual child of type {typeof(T).Name} was found.");
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
                yield return match;
            foreach (var descendant in FindVisualChildren<T>(child))
                yield return descendant;
        }
    }

    [Fact]
    public void DarkWebPageView_BindsSidebarFiltersWalletRowsArtworkAndBuyStates()
    {
        StaTestRunner.Run(() =>
        {
            var (game, page, disposables) = Create();
            using var _ = new DisposeAll(disposables);
            var view = new DarkWebPageView { DataContext = page }.WithTheme();
            var host = new Grid { Width = 720, Height = 700 };
            host.Children.Add(view);
            host.Measure(new Size(720, 700));
            host.Arrange(new Rect(0, 0, 720, 700));
            Layout(host);

            Assert.IsType<NullByte.Presentation.Interfaces.Enhanced.Controls.ActivityPageFrame>(view.FindName("DarkWebFrame"));
            var sort = Assert.IsType<TextBlock>(view.FindName("DarkWebSortIndicator"));
            Assert.Equal("Price \u2191", sort.Text);

            var filters = Assert.IsType<ItemsControl>(view.FindName("DarkWebFilterList"));
            Assert.Equal(5, filters.Items.Count);
            var filterButton = FindVisualChild<Button>(filters.ItemContainerGenerator.ContainerFromIndex(0));
            Assert.Same(page.SelectFilterCommand, filterButton.Command);
            Assert.Equal("All offers, 7 programs", AutomationProperties.GetName(filterButton));
            Assert.Equal("Selected", AutomationProperties.GetItemStatus(filterButton));
            Assert.True(filterButton.Focusable);

            var wallet = Assert.IsType<TextBlock>(view.FindName("DarkWebWalletText"));
            Assert.Equal("$4,000.00", wallet.Text);
            var owned = Assert.IsType<TextBlock>(view.FindName("DarkWebOwnedSummary"));
            Assert.Equal("2 of 7 programs owned", owned.Text);
            var empty = Assert.IsType<Border>(view.FindName("DarkWebEmptyState"));
            Assert.Equal(Visibility.Collapsed, empty.Visibility);

            var listings = Assert.IsType<ItemsControl>(view.FindName("DarkWebListingList"));
            Assert.Equal(7, listings.Items.Count);

            var first = listings.ItemContainerGenerator.ContainerFromIndex(0);
            var firstRow = FindByName<Border>(first, "ProgramRow");
            Assert.Equal(page.Offers[0].RowAutomationName, AutomationProperties.GetName(firstRow));
            var art = FindByName<Image>(first, "ProgramArt");
            var bitmap = Assert.IsType<System.Windows.Media.Imaging.BitmapImage>(art.Source);
            Assert.Equal(256, bitmap.PixelWidth);
            Assert.False(art.IsHitTestVisible);
            Assert.False(art.Focusable);
            Assert.Equal(string.Empty, AutomationProperties.GetName(art));
            var buy = FindByName<Button>(first, "BuyButton");
            Assert.Same(page.BuyCommand, buy.Command);
            Assert.Same(page.Offers[0], buy.CommandParameter);
            Assert.True(buy.IsEnabled);
            Assert.True(buy.Focusable);
            Assert.Equal("Buy", buy.Content);
            Assert.Equal("Buy NUKE for $100", AutomationProperties.GetName(buy));
            Assert.Equal("Buy NUKE for $100.", AutomationProperties.GetHelpText(buy));

            var ownedContainer = listings.ItemContainerGenerator.ContainerFromIndex(1);
            var ownedBuy = FindByName<Button>(ownedContainer, "BuyButton");
            Assert.False(ownedBuy.IsEnabled);
            Assert.Equal("Acquired", ownedBuy.Content);
            Assert.Equal("Acquired - already owned", AutomationProperties.GetName(ownedBuy));
            Assert.Equal("Already owned.", AutomationProperties.GetHelpText(ownedBuy));

            var unaffordableContainer = listings.ItemContainerGenerator.ContainerFromIndex(3);
            var unaffordableBuy = FindByName<Button>(unaffordableContainer, "BuyButton");
            Assert.False(unaffordableBuy.IsEnabled);
            Assert.Equal("Can't afford", unaffordableBuy.Content);
            Assert.Equal("Can't afford - need $6,000 more", AutomationProperties.GetName(unaffordableBuy));
            var price = FindByName<TextBlock>(unaffordableContainer, "PriceTextBlock");
            Assert.Equal("$10,000", price.Text);
            Assert.Equal(Color.FromRgb(0xF8, 0x71, 0x71), Assert.IsType<SolidColorBrush>(price.Foreground).Color);

            var expensiveContainer = listings.ItemContainerGenerator.ContainerFromIndex(6);
            var expensiveBuy = FindByName<Button>(expensiveContainer, "BuyButton");
            Assert.Equal("Can't afford - need $1,496,000 more", AutomationProperties.GetName(expensiveBuy));

            game.Publish(View(50m));
            Layout(host);

            var sameContainer = listings.ItemContainerGenerator.ContainerFromIndex(0);
            var sameBuy = FindByName<Button>(sameContainer, "BuyButton");
            Assert.Same(buy, sameBuy);
            Assert.Same(page.Offers[0], sameBuy.CommandParameter);
            Assert.False(sameBuy.IsEnabled);
            Assert.Equal("Can't afford", sameBuy.Content);
            Assert.Equal("Can't afford - need $50 more", AutomationProperties.GetName(sameBuy));
            Assert.Equal("Need $50 more.", AutomationProperties.GetHelpText(sameBuy));
            Assert.Equal("$50.00", wallet.Text);
        });
    }

    [Fact]
    public void DarkWebPageView_EmptyFilter_ShowsMessageAndHintOnlyWhenPresent()
    {
        StaTestRunner.Run(() =>
        {
            var catalog = new ProgramCatalogQueryResult(
            [
                Offer("brutessh", "BruteSSH", 1000m, ProgramCategory.PortOpener, "Force the front door.")
            ]);
            var (_, page, disposables) = Create(() => catalog);
            using var _ = new DisposeAll(disposables);
            var view = new DarkWebPageView { DataContext = page };
            var host = new Grid { Width = 720, Height = 700 };
            host.Children.Add(view);
            host.Measure(new Size(720, 700));
            host.Arrange(new Rect(0, 0, 720, 700));
            Layout(host);

            page.SelectFilterCommand.Execute(page.Filters.Single(option => option.Filter == ProgramListingFilter.Root));
            Layout(host);

            var empty = Assert.IsType<Border>(view.FindName("DarkWebEmptyState"));
            Assert.Equal(Visibility.Visible, empty.Visibility);
            var message = FindVisualChild<TextBlock>(empty);
            Assert.Equal("No programs match this filter.", message.Text);
            var hint = Assert.IsType<TextBlock>(view.FindName("DarkWebEmptyHint"));
            Assert.Equal(Visibility.Visible, hint.Visibility);
            Assert.Equal("Switch back to All offers.", hint.Text);

            page.SelectFilterCommand.Execute(page.Filters.Single(option => option.Filter == ProgramListingFilter.Owned));
            Layout(host);

            Assert.Equal(Visibility.Visible, empty.Visibility);
            Assert.Equal("You do not own any programs yet.", message.Text);
            Assert.Equal(Visibility.Collapsed, hint.Visibility);
        });
    }

    [Fact]
    public void DarkWebPageView_At1200x800_DoesNotClipHorizontallyAndFitsRows()
    {
        StaTestRunner.Run(() =>
        {
            var (_, page, disposables) = Create();
            using var _ = new DisposeAll(disposables);
            var view = new DarkWebPageView { DataContext = page }.WithTheme();
            var host = new Grid { Width = 1200, Height = 800 };
            host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
            var content = new Border { Padding = new Thickness(16), Child = view };
            Grid.SetColumn(content, 1);
            host.Children.Add(content);
            host.Measure(new Size(1200, 800));
            host.Arrange(new Rect(0, 0, 1200, 800));
            Layout(host);

            Assert.True(view.ActualWidth > 0d);
            Assert.True(view.ActualHeight > 0d);
            Assert.InRange(content.ActualWidth, 680d, 740d);

            var filters = Assert.IsType<ItemsControl>(view.FindName("DarkWebFilterList"));
            var filterButton = FindVisualChild<Button>(filters.ItemContainerGenerator.ContainerFromIndex(0));
            Assert.True(filterButton.ActualWidth > 0d);

            var listings = Assert.IsType<ItemsControl>(view.FindName("DarkWebListingList"));
            Assert.Equal(7, listings.Items.Count);
            for (var index = 0; index < listings.Items.Count; index++)
            {
                var container = listings.ItemContainerGenerator.ContainerFromIndex(index);
                var row = FindByName<Border>(container, "ProgramRow");
                Assert.True(row.ActualWidth > 0d);
                Assert.True(row.ActualHeight >= 60d);
                Assert.True(row.ActualWidth <= view.ActualWidth + 0.5d);
                var buy = FindByName<Button>(container, "BuyButton");
                Assert.True(buy.ActualWidth > 0d);
                Assert.True(buy.ActualHeight > 0d);
            }

            var scrollViewers = FindVisualChildren<ScrollViewer>(view).ToList();
            Assert.NotEmpty(scrollViewers);
            foreach (var scrollViewer in scrollViewers)
            {
                Assert.True(scrollViewer.ScrollableWidth <= 0.5d);
                Assert.True(scrollViewer.ScrollableHeight <= 0.5d);
            }
        });
    }

    private sealed class DisposeAll(IEnumerable<IDisposable> disposables) : IDisposable
    {
        private readonly IDisposable[] items = disposables.Reverse().ToArray();

        public void Dispose()
        {
            foreach (var item in items)
                item.Dispose();
        }
    }
}

using CommunityToolkit.Mvvm.Input;
using MahApps.Metro.IconPacks;
using NullByte.Presentation.Interfaces.Enhanced.Controls;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Tests.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Views;

public sealed class PageHeaderViewTests
{
    [Fact]
    public void PageHeaderView_WhenHeaderAndActionContentAssigned_RendersSharedBreadcrumbAndSlot()
    {
        StaTestRunner.Run(() =>
        {
            var command = new RelayCommand(() => { });
            var header = new PageHeaderViewModel("System", command);
            var rightContent = new TextBlock { Text = "// SECURE CHANNEL" };
            var pageContext = new object();
            var view = new PageHeaderView
            {
                DataContext = pageContext,
                Header = header,
                RightContent = rightContent
            }.WithTheme();
            var host = new Grid { Width = 800, Height = 80 };
            host.Children.Add(view);
            host.Measure(new Size(800, 80));
            host.Arrange(new Rect(0, 0, 800, 80));
            host.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            var surface = Assert.IsType<Border>(view.FindName("HeaderSurface"));
            var breadcrumb = Assert.IsType<StackPanel>(view.FindName("Breadcrumb"));
            var back = Assert.IsType<Button>(view.FindName("BackButton"));
            var title = Assert.IsType<TextBlock>(view.FindName("TitleText"));
            var actions = Assert.IsType<ContentPresenter>(view.FindName("PageActions"));

            var backPanel = Assert.IsType<StackPanel>(back.Content);
            var icon = Assert.IsType<PackIconLucide>(backPanel.Children[0]);

            Assert.Equal(header, breadcrumb.DataContext);
            Assert.Same(command, back.Command);
            Assert.Same(view.FindResource("PageHeaderBackButtonStyle"), back.Style);
            Assert.Equal(PackIconLucideKind.House, icon.Kind);
            Assert.Equal("Back", Assert.IsType<TextBlock>(backPanel.Children[1]).Text);
            Assert.Equal("System", title.Text);
            Assert.Equal(new Thickness(0, 0, 0, 1), surface.BorderThickness);
            Assert.Same(rightContent, actions.Content);
            Assert.Same(pageContext, rightContent.DataContext);
            Assert.Equal(Color.FromRgb(0x0D, 0x12, 0x10), Assert.IsType<SolidColorBrush>(surface.Background).Color);
        });
    }
}

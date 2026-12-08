using System.Windows;
using System.Windows.Media.Animation;
using MahApps.Metro.Controls;
using NullByte.ViewModels.Shell;

namespace NullByte.Views.Shell;

public partial class ShellWindow : MetroWindow
{
    private static readonly TimeSpan FadeOutDuration = TimeSpan.FromMilliseconds(350);
    private static readonly TimeSpan FadeInDuration = TimeSpan.FromMilliseconds(450);

    public ShellWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ShellViewModel oldViewModel)
            oldViewModel.StartupCompleted -= OnStartupCompleted;

        if (e.NewValue is ShellViewModel newViewModel)
            newViewModel.StartupCompleted += OnStartupCompleted;
    }

    private void OnStartupCompleted(object? sender, EventArgs e)
    {
        var fadeOut = new DoubleAnimation
        {
            From = 1,
            To = 0,
            Duration = FadeOutDuration,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };

        fadeOut.Completed += (_, _) =>
        {
            if (DataContext is not ShellViewModel viewModel)
                return;

            ContentHost.BeginAnimation(UIElement.OpacityProperty, null);
            ContentHost.Opacity = 0;
            viewModel.ShowWorkspace();

            var fadeIn = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = FadeInDuration,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            ContentHost.BeginAnimation(UIElement.OpacityProperty, fadeIn);
        };

        ContentHost.BeginAnimation(UIElement.OpacityProperty, fadeOut);
    }
}

using System.Windows;
using System.Windows.Controls;

namespace NullByte.Presentation.Interfaces.Enhanced.Controls;

/// <summary>
/// Shared Enhanced activity page frame: site sidebar, title, content and status line.
/// The template lives in Resources/ActivityPageStyles.xaml.
/// </summary>
public sealed class ActivityPageFrame : Control
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title),
        typeof(string),
        typeof(ActivityPageFrame),
        new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty SidebarProperty = DependencyProperty.Register(
        nameof(Sidebar),
        typeof(object),
        typeof(ActivityPageFrame),
        new PropertyMetadata(null));

    public static readonly DependencyProperty ContentProperty = DependencyProperty.Register(
        nameof(Content),
        typeof(object),
        typeof(ActivityPageFrame),
        new PropertyMetadata(null));

    public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(
        nameof(Status),
        typeof(string),
        typeof(ActivityPageFrame),
        new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ActionsProperty = DependencyProperty.Register(
        nameof(Actions),
        typeof(object),
        typeof(ActivityPageFrame),
        new PropertyMetadata(null));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public object? Sidebar
    {
        get => GetValue(SidebarProperty);
        set => SetValue(SidebarProperty, value);
    }

    public object? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    public string Status
    {
        get => (string)GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }

    public object? Actions
    {
        get => GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }
}

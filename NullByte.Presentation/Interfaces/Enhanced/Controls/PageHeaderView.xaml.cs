using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace NullByte.Presentation.Interfaces.Enhanced.Controls;

public partial class PageHeaderView : UserControl
{
    public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(
        nameof(Header),
        typeof(PageHeaderViewModel),
        typeof(PageHeaderView),
        new PropertyMetadata(null));

    public static readonly DependencyProperty RightContentProperty = DependencyProperty.Register(
        nameof(RightContent),
        typeof(object),
        typeof(PageHeaderView),
        new PropertyMetadata(null));

    public PageHeaderView()
    {
        InitializeComponent();
    }

    public PageHeaderViewModel? Header
    {
        get => (PageHeaderViewModel?)GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public object? RightContent
    {
        get => GetValue(RightContentProperty);
        set => SetValue(RightContentProperty, value);
    }
}

using System.Windows;
using System.Windows.Controls;

namespace NullByte.Presentation.Interfaces.Enhanced.Controls;

public sealed class NavigationTabButton : Button
{
    public static readonly DependencyProperty IsSelectedProperty = DependencyProperty.Register(
        nameof(IsSelected),
        typeof(bool),
        typeof(NavigationTabButton),
        new PropertyMetadata(false));

    public bool IsSelected
    {
        get => (bool)GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }
}

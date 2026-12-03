using System.Windows;

namespace NullByte.Services;

public interface IThemeService
{
    AppTheme CurrentTheme { get; }
    void SetWindow(Window window);
    void Apply(AppTheme theme);
}

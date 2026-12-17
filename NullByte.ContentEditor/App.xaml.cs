using ControlzEx.Theming;
using System.Windows;

namespace NullByte.ContentEditor;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Match the game's ThemeService: apply the MahApps Dark.Green theme
        // after the application resources have been loaded.
        ThemeManager.Current.ChangeTheme(this, "Dark.Green");
    }
}

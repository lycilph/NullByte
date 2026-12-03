using System.Windows;
using NullByte.ViewModels;
using NullByte.Views;

namespace NullByte;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var shell = new ShellWindow()
        {
            DataContext = new ShellViewModel()
            {
                Current = new MainViewModel()
            }
        };
        shell.Show();
    }
}


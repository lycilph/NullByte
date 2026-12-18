using ControlzEx.Theming;
using Microsoft.Extensions.DependencyInjection;
using NullByte.ContentEditor.ViewModels.Shell;
using NullByte.ContentEditor.ViewModels.Graph;
using NullByte.ContentEditor.ViewModels.Workspace;
using NullByte.ContentEditor.Services.Navigation;
using NullByte.ContentEditor.Services.Dialogs;
using NullByte.ContentEditor.ViewModels.Wizards;
using NullByte.ContentEditor.ViewModels.Overview;
using NullByte.ContentEditor.ViewModels.Publish;
using NullByte.ContentEditor.ViewModels.Drawer;
using System.Windows;

namespace NullByte.ContentEditor;

public partial class App : Application
{
    private ServiceProvider? services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        services = ConfigureServices();
        ThemeManager.Current.ChangeTheme(this, "Dark.Green");

        var shell = services.GetRequiredService<ShellWindow>();
        MainWindow = shell;
        shell.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        services?.Dispose();
        base.OnExit(e);
    }

    private static ServiceProvider ConfigureServices()
    {
        var registrations = new ServiceCollection();
        registrations.AddSingleton<INavigationService, NavigationService>();
        registrations.AddSingleton<IDialogService, WpfDialogService>();
        registrations.AddSingleton<ShellViewModel>();
        registrations.AddSingleton<GraphViewModel>();
        registrations.AddSingleton<WorkspaceViewModel>();
        registrations.AddSingleton<WizardsViewModel>();
        registrations.AddSingleton<OverviewViewModel>();
        registrations.AddSingleton<PublishViewModel>();
        registrations.AddSingleton<DrawerViewModel>();
        registrations.AddSingleton<ShellWindow>();
        return registrations.BuildServiceProvider();
    }
}

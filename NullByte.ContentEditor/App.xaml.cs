using ControlzEx.Theming;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using NullByte.ContentEditor.Services.Content;
using NullByte.ContentEditor.Services.Dialogs;
using NullByte.ContentEditor.Services.Navigation;
using NullByte.ContentEditor.ViewModels.Drawer;
using NullByte.ContentEditor.ViewModels.Graph;
using NullByte.ContentEditor.ViewModels.Overview;
using NullByte.ContentEditor.ViewModels.Publish;
using NullByte.ContentEditor.ViewModels.Shell;
using NullByte.ContentEditor.ViewModels.Wizards;
using NullByte.ContentEditor.ViewModels.Workspace;
using NullByte.Infrastructure.ContentEditing;
using System.IO;
using System.Windows;

namespace NullByte.ContentEditor;

public partial class App : Application
{
    private ServiceProvider? services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var rootResolver = new ContentEditorRootResolver();
        string? contentRoot = null;
        try
        {
            contentRoot = rootResolver.Resolve(
                Environment.GetCommandLineArgs().Skip(1),
                AppContext.BaseDirectory,
                Environment.CurrentDirectory);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or InvalidOperationException)
        {
            MessageBox.Show(exception.Message, "Content root", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        while (contentRoot is null)
        {
            var picker = new OpenFolderDialog
            {
                Title = "Select the source Content directory",
                InitialDirectory = Environment.CurrentDirectory
            };

            if (picker.ShowDialog() != true)
            {
                Shutdown();
                return;
            }

            try
            {
                contentRoot = rootResolver.ValidateExplicitRoot(picker.FolderName);
            }
            catch (Exception exception) when (exception is ArgumentException or IOException or InvalidOperationException)
            {
                MessageBox.Show(exception.Message, "Invalid content directory", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        try
        {
            rootResolver.Save(contentRoot);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                $"The content directory is available, but its location could not be saved for the next launch.\n\n{exception.Message}",
                "Content root setting",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        services = ConfigureServices(contentRoot, rootResolver);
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

    private static ServiceProvider ConfigureServices(string contentRoot, ContentEditorRootResolver rootResolver)
    {
        var registrations = new ServiceCollection();
        registrations.AddSingleton<INavigationService, NavigationService>();
        registrations.AddSingleton<IDialogService, WpfDialogService>();
        registrations.AddSingleton(rootResolver);
        registrations.AddSingleton<IContentSessionService>(provider =>
            new ContentSessionService(contentRoot, provider.GetRequiredService<ContentEditorRootResolver>()));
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

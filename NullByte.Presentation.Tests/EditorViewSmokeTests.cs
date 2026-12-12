using NullByte.Core.Scripting;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Workspace;
using NullByte.Views.Workspace;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests;

/// <summary>
/// Serializes the editor view smoke tests: they create a process-wide WPF
/// <see cref="Application"/>, which must not run concurrently with other tests
/// that capture <see cref="Application.Current"/> or the current dispatcher.
/// </summary>
[CollectionDefinition("EditorViewSmoke", DisableParallelization = true)]
public sealed class EditorViewSmokeCollection;

/// <summary>
/// Smoke test: constructing and showing the editor view (with its AvalonEdit surface,
/// panels and overlays) must not throw. Runs the view on a dedicated STA thread with a
/// minimal WPF application hosting the same theme/style dictionaries the real app merges.
/// </summary>
[Collection("EditorViewSmoke")]
public sealed class EditorViewSmokeTests
{
    [Fact]
    public void EditorView_WhenShownWithDefaultDocument_DoesNotThrow()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                RunScenario();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Editor view smoke scenario timed out.");
        Assert.True(failure is null, failure?.ToString());
    }

    private static void RunScenario()
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var source in new[]
        {
            "Resources/Themes/Dark.xaml",
            "Resources/Styles/Panels.xaml",
            "Resources/Styles/Typography.xaml",
            "Resources/Styles/Buttons.xaml"
        })
        {
            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/NullByte;component/{source}", UriKind.Absolute)
            });
        }

        var viewModel = new EditorViewModel(new FakeUserDialogService());
        var view = new EditorView { DataContext = viewModel };
        var window = new Window
        {
            Content = view,
            Width = 1400,
            Height = 900,
            ShowInTaskbar = false
        };

        window.Show();
        PumpFor(TimeSpan.FromMilliseconds(700));

        viewModel.SelectedDocument.Text = "await nb.HackAsync();";
        PumpFor(TimeSpan.FromMilliseconds(700));

        // Realize the tab strip with several documents, switch tabs, and populate the
        // problems/RAM templates so their bindings are exercised at runtime.
        viewModel.NewDocumentCommand.Execute(null);
        viewModel.SelectedDocument.SetDocument("scripts/tool.cs", "await nb.ScanAsync();");
        viewModel.SelectedDocument.Diagnostics.Add(new ScriptRamDiagnostic(
            "CS0117", "Example error", ScriptRamDiagnosticSeverity.Error, "scripts/tool.cs", 1, 7));
        viewModel.SelectedDocument.RamBreakdown.Add(new ScriptRamCostEntry("nb.ScanAsync", 0.2));
        viewModel.ShowFindWidget();
        viewModel.ToggleRamPanelCommand.Execute(null);
        viewModel.ToggleRamPanelCommand.Execute(null);
        PumpFor(TimeSpan.FromMilliseconds(700));

        viewModel.ActivatePreviousDocument();
        PumpFor(TimeSpan.FromMilliseconds(300));

        window.Close();
        application.Shutdown();
        Dispatcher.CurrentDispatcher.InvokeShutdown();
    }

    private static void PumpFor(TimeSpan duration)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = duration };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private sealed class FakeUserDialogService : IUserDialogService
    {
        public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(true);

        public Task ShowInformationAsync(string title, string message) => Task.CompletedTask;

        public Task ShowErrorAsync(string title, string message) => Task.CompletedTask;
    }
}

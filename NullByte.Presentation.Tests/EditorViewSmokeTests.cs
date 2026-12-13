using ICSharpCode.AvalonEdit;
using NullByte.Core.Scripting;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Workspace;
using NullByte.Views.Workspace;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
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

        var editor = FindVisualChild<TextEditor>(view)
            ?? throw new InvalidOperationException("AvalonEdit TextEditor was not found in the visual tree.");
        var firstDocument = viewModel.SelectedDocument;
        firstDocument.Text = string.Join(
            Environment.NewLine,
            Enumerable.Range(1, 80).Select(line => $"Line {line}: {new string('x', 120)}"));
        PumpFor(TimeSpan.FromMilliseconds(300));

        // Exercise the state that must remain attached to the first tab, including
        // the document's own undo stack.
        editor.Document.Insert(editor.Document.TextLength, Environment.NewLine + "// undo marker");
        editor.CaretOffset = 100;
        editor.Select(50, 10);
        editor.ScrollToLine(40);
        ((IScrollInfo)editor.TextArea.TextView).SetHorizontalOffset(80);
        PumpFor(TimeSpan.FromMilliseconds(300));

        var expectedCaret = editor.CaretOffset;
        var expectedSelectionStart = editor.SelectionStart;
        var expectedSelectionLength = editor.SelectionLength;
        var expectedScroll = editor.TextArea.TextView.ScrollOffset;

        // Create another tab and switch back. The shared TextEditor should restore
        // the original document's text, caret, selection, scroll and undo history.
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

        Assert.Same(firstDocument, viewModel.SelectedDocument);
        Assert.Contains("// undo marker", editor.Document.Text);
        Assert.Equal(expectedCaret, editor.CaretOffset);
        Assert.Equal(expectedSelectionStart, editor.SelectionStart);
        Assert.Equal(expectedSelectionLength, editor.SelectionLength);
        Assert.InRange(Math.Abs(expectedScroll.X - editor.TextArea.TextView.ScrollOffset.X), 0, 1);
        Assert.InRange(Math.Abs(expectedScroll.Y - editor.TextArea.TextView.ScrollOffset.Y), 0, 1);
        Assert.True(editor.Document.UndoStack.CanUndo);

        viewModel.UndoCommand.Execute(null);
        PumpFor(TimeSpan.FromMilliseconds(100));
        Assert.DoesNotContain("// undo marker", editor.Document.Text);

        window.Close();
        application.Shutdown();
        Dispatcher.CurrentDispatcher.InvokeShutdown();
    }


    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
                return match;

            var descendant = FindVisualChild<T>(child);
            if (descendant is not null)
                return descendant;
        }

        return null;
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

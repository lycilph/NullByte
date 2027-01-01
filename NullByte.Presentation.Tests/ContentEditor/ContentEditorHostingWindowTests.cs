using NullByte.Presentation.Application;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.Interfaces.Classic;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Startup;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ContentEditorHostingWindowTests
{
    [Fact]
    public void OpenContentEditor_FromDebugPanel_ClosesPanelAndOpensInCurrentWindowHost()
    {
        using var fixture = new HostingFixture();
        fixture.Host.Debug!.IsPanelVisible = true;

        Assert.True(fixture.Host.OpenContentEditorCommand.CanExecute(null));
        fixture.Host.OpenContentEditorCommand.Execute(null);

        Assert.False(fixture.Host.Debug.IsPanelVisible);
        Assert.True(fixture.ContentEditor.IsOpen);
        Assert.NotNull(fixture.ContentEditor.Editor);
        Assert.False(fixture.Host.ToggleDebugPanelCommand.CanExecute(null));
    }

    [Fact]
    public void OpenContentEditor_BeforeStartupDismisses_IsDisabled()
    {
        using var fixture = new HostingFixture(dismissStartup: false);

        Assert.False(fixture.Host.OpenContentEditorCommand.CanExecute(null));
        fixture.Host.OpenContentEditorCommand.Execute(null);

        Assert.False(fixture.ContentEditor.IsOpen);
    }

    [Fact]
    public void CloseContentEditor_KeepsSessionAndRestoresDebugToggle()
    {
        using var fixture = new HostingFixture();
        fixture.Host.OpenContentEditorCommand.Execute(null);
        var editor = fixture.ContentEditor.Editor;

        fixture.ContentEditor.CloseCommand.Execute(null);

        Assert.False(fixture.ContentEditor.IsOpen);
        Assert.Same(editor, fixture.ContentEditor.Editor);
        Assert.True(fixture.Host.ToggleDebugPanelCommand.CanExecute(null));
    }

    [Fact]
    public void StartupRestart_ClosesOpenContentEditor()
    {
        using var fixture = new HostingFixture();
        fixture.Host.OpenContentEditorCommand.Execute(null);
        Assert.True(fixture.ContentEditor.IsOpen);

        fixture.Startup.RestartCommand.Execute(null);

        Assert.False(fixture.ContentEditor.IsOpen);
        Assert.False(fixture.Host.OpenContentEditorCommand.CanExecute(null));
    }

    private sealed class HostingFixture : IDisposable
    {
        public HostingFixture(bool dismissStartup = true)
        {
            Startup = new StartupViewModel(startWithAnimation: false);
            if (dismissStartup)
            {
                Startup.Skip();
                Startup.Dismiss();
            }

            var game = new FakeGame();
            TerminalViewModel = new TerminalViewModel(
                game,
                new FakeTerminal(),
                new ImmediateDispatcher(),
                new TerminalCommandCatalog([]),
                new TerminalCompletionContext(game));
            Activity = new ActivityPresenter(game, new ImmediateDispatcher());
            Classic = new ClassicInterfaceComposition(
                game,
                TerminalViewModel,
                Activity,
                Startup,
                new ImmediateDispatcher());
            Debug = new DebugViewModel(game, new ImmediateDispatcher());
            ContentEditor = new ContentEditorHostViewModel(ContentLoader.DefaultDirectory);
            Host = new MainWindowViewModel(Startup);
            Host.AttachPresentation(
                new StubInterfaceSelection(InterfaceKind.Classic),
                Debug,
                [Classic],
                ContentEditor);
        }

        public StartupViewModel Startup { get; }

        public TerminalViewModel TerminalViewModel { get; }

        public ActivityPresenter Activity { get; }

        public ClassicInterfaceComposition Classic { get; }

        public DebugViewModel Debug { get; }

        public ContentEditorHostViewModel ContentEditor { get; }

        public MainWindowViewModel Host { get; }

        public void Dispose()
        {
            Host.Dispose();
            Debug.Dispose();
            Classic.Dispose();
            Activity.Dispose();
            TerminalViewModel.Dispose();
        }
    }
}

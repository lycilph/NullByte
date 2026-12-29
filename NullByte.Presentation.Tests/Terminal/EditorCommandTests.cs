using NullByte.Core.Gameplay.Files;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Application.Interface;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class EditorCommandTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EditCommand_MissingEnhancedFile_CreatesEmptyFileAndRequestsEditor()
    {
        var opened = new List<string>();
        using var host = TerminalTestHost.Create(
            interfaceSelection: new StubInterfaceSelection(InterfaceKind.Enhanced),
            editRequested: opened.Add);

        var output = await host.Terminal.ExecuteAsync("edit notes/new.cs", TestCancellation);
        var content = await host.Game.QueryAsync(new GetFileContentQuery("home", "notes/new.cs"), TestCancellation);

        Assert.DoesNotContain(output, entry => entry.Kind == NullByte.Presentation.Terminal.TerminalEntryKind.Error);
        Assert.Equal(["/notes/new.cs"], opened);
        Assert.NotNull(content);
        Assert.Equal(string.Empty, content.Content);
    }

    [Fact]
    public async Task EditCommand_ExistingFile_RequestsEditorWithoutReadingContent()
    {
        var opened = new List<string>();
        using var host = TerminalTestHost.Create(
            interfaceSelection: new StubInterfaceSelection(InterfaceKind.Enhanced),
            editRequested: opened.Add);

        var output = await host.Terminal.ExecuteAsync("edit readme.txt", TestCancellation);

        Assert.DoesNotContain(output, entry => entry.Kind == NullByte.Presentation.Terminal.TerminalEntryKind.Error);
        Assert.Equal(["/readme.txt"], opened);
        Assert.NotNull(await host.Game.QueryAsync(new GetFileContentQuery("home", "readme.txt"), TestCancellation));
    }

    [Fact]
    public async Task EditCommand_ClassicInterface_IsUnavailable()
    {
        var opened = new List<string>();
        using var host = TerminalTestHost.Create(
            interfaceSelection: new StubInterfaceSelection(InterfaceKind.Classic),
            editRequested: opened.Add);

        var output = await host.Terminal.ExecuteAsync("edit readme.txt", TestCancellation);

        Assert.Empty(opened);
        Assert.Contains(output, entry => entry.Kind == NullByte.Presentation.Terminal.TerminalEntryKind.Error);
        Assert.False(host.Catalog.Find("edit")!.IsAvailable());
    }
}

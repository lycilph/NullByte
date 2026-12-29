using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;
using NullByte.Presentation.Shared.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class TerminalCompletionViewModelTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("cp")]
    [InlineData("copy")]
    [InlineData("scp")]
    [InlineData("run")]
    [InlineData("mem")]
    public async Task CompleteAsync_FileArgument_NavigatesDirectoriesAndCompletesFiles(string command)
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();

        viewModel.Input = command + " scr";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal(command + " scripts/", viewModel.Input);

        viewModel.Input += "he";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal(command + " scripts/hello.cs ", viewModel.Input);
    }

    [Fact]
    public async Task CompleteAsync_UniqueCommandPrefix_InsertsCanonicalCommandAndSpace()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();
        viewModel.Input = "SCA";

        var handled = await viewModel.CompleteAsync();

        Assert.True(handled);
        Assert.Equal("scan ", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);
        Assert.Empty(viewModel.CompletionCandidates);
        Assert.Null(viewModel.HighlightedCandidate);
    }

    [Fact]
    public async Task CompleteAsync_NoProgressAmbiguity_OpensPopupWithoutChangingText()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();
        viewModel.Input = "P";

        var handled = await viewModel.CompleteAsync();

        Assert.True(handled);
        Assert.Equal("P", viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(["pause", "programs", "ps", "pwd"], viewModel.CompletionCandidates);
        Assert.Equal("pause", viewModel.HighlightedCandidate);
    }

    [Fact]
    public async Task CompleteAsync_AmbiguousPrefixWithProgress_InsertsLongestCommonPrefixAndOpensPopup()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        await WriteFileAsync(host, "alpha.txt");
        await WriteFileAsync(host, "alpine.txt");
        using var viewModel = host.CreateViewModel();
        viewModel.Input = "cat al";

        var handled = await viewModel.CompleteAsync();

        Assert.True(handled);
        Assert.Equal("cat alp", viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(["alpha.txt", "alpine.txt"], viewModel.CompletionCandidates);
        Assert.Equal("alpha.txt", viewModel.HighlightedCandidate);
    }

    [Fact]
    public async Task CompleteAsync_EmptyArgumentToken_OpensPopupWithAllCandidates()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();
        viewModel.Input = "ls ";

        var handled = await viewModel.CompleteAsync();

        Assert.True(handled);
        Assert.Equal("ls ", viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(["notes/", "scripts/"], viewModel.CompletionCandidates);
        Assert.Equal("notes/", viewModel.HighlightedCandidate);
    }

    [Fact]
    public async Task CompleteAsync_EmptyInput_OpensPopupWithAvailableCommands()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: false);
        using var viewModel = host.CreateViewModel();
        viewModel.Input = string.Empty;

        var handled = await viewModel.CompleteAsync();

        Assert.True(handled);
        Assert.Equal(string.Empty, viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(host.Catalog.GetCompletionCommandNames(), viewModel.CompletionCandidates);
        Assert.Equal(viewModel.CompletionCandidates[0], viewModel.HighlightedCandidate);
        Assert.DoesNotContain("connect", viewModel.CompletionCandidates);
        Assert.DoesNotContain("save", viewModel.CompletionCandidates);
    }

    [Fact]
    public async Task CompleteAsync_UniquePathMatches_InsertCanonicalPathsWithCorrectSuffix()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();

        viewModel.Input = "cd no";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("cd notes/", viewModel.Input);

        viewModel.Input = "cat notes/bo";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("cat notes/boot.txt ", viewModel.Input);

        viewModel.Input = "cat readme";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("cat readme.txt ", viewModel.Input);
    }

    [Fact]
    public async Task CompleteAsync_FreeFormOrNoMatch_LeavesInputAndPopupUnchanged()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();

        viewModel.Input = "hack ";
        Assert.False(await viewModel.CompleteAsync());
        Assert.Equal("hack ", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);

        viewModel.Input = "cat zzz";
        Assert.False(await viewModel.CompleteAsync());
        Assert.Equal("cat zzz", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);

        viewModel.Input = "write readme.txt hello";
        Assert.False(await viewModel.CompleteAsync());
        Assert.Equal("write readme.txt hello", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);
    }

    [Fact]
    public async Task CompleteAsync_Study_CompletesCoursesAndEligibleFacilities()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();

        viewModel.Input = "study ";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("study ", viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(["algorithms", "computer-science", "leadership", "management"], viewModel.CompletionCandidates);

        viewModel.Input = "study algo";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("study algorithms ", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);

        viewModel.Input = "study algorithms ";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("study algorithms ", viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(["rothman-university", "summit-university"], viewModel.CompletionCandidates);

        viewModel.Input = "study computer-science roth";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("study computer-science rothman-university ", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);
    }

    [Fact]
    public async Task CompleteAsync_Rm_CompletesOptionsPathsAndPositionAfterOption()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();

        viewModel.Input = "rm -";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("rm -", viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(["--recursive", "-r"], viewModel.CompletionCandidates);

        viewModel.Input = "rm --";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("rm --recursive ", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);

        viewModel.Input = "rm -r ";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("rm -r ", viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(["notes/", "readme.txt", "scripts/"], viewModel.CompletionCandidates);
    }

    [Fact]
    public async Task CompleteAsync_ConnectAndCancel_UseLiveDiscoveredServersAndTerminalOperations()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();

        viewModel.Input = "connect ";
        Assert.False(await viewModel.CompleteAsync());
        Assert.False(viewModel.IsCompletionOpen);

        await host.Game.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        viewModel.Input = "connect ";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("connect ", viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(["campus-wifi", "kiosk-04", "mill-office", "n00dles"], viewModel.CompletionCandidates);

        viewModel.Input = "connect ca";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("connect campus-wifi ", viewModel.Input);

        await host.Game.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, TestCancellation);
        await SendHackAsync(host, Actor.Terminal);
        await SendHackAsync(host, Actor.Terminal);
        await SendHackAsync(host, Actor.Script("script-1"));
        viewModel.Input = "cancel ";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("cancel ", viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(["1", "2"], viewModel.CompletionCandidates);
    }

    [Fact]
    public async Task CompleteAsync_SaveAndLoad_UseConfiguredSlotsAndRefreshOnEachTab()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "slot-2.json"), "{}", TestCancellation);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "slot-1.json"), "{}", TestCancellation);
        var saves = new SaveGameService(
            directory.Path,
            snapshot => throw new InvalidOperationException("Slot listing must not load saves."));
        using var host = TerminalTestHost.Create(connectUnlocked: true, useSession: true, saves: saves);
        using var viewModel = host.CreateViewModel();

        viewModel.Input = "save ";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("save ", viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(["slot-1", "slot-2"], viewModel.CompletionCandidates);

        viewModel.Input = "save sl";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("save slot-", viewModel.Input);
        Assert.True(viewModel.IsCompletionOpen);
        Assert.Equal(["slot-1", "slot-2"], viewModel.CompletionCandidates);

        File.Delete(Path.Combine(directory.Path, "slot-2.json"));
        viewModel.Input = "load ";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("load slot-1 ", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);
    }

    [Fact]
    public async Task CompleteAsync_HighlightNavigationAndAcceptance_DoNotWrapAndInsertSelectedCandidate()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        await WriteFileAsync(host, "alpha.txt");
        await WriteFileAsync(host, "alpine.txt");
        using var viewModel = host.CreateViewModel();
        viewModel.Input = "cat al";
        Assert.True(await viewModel.CompleteAsync());
        Assert.Equal("alpha.txt", viewModel.HighlightedCandidate);

        viewModel.MoveCompletionHighlight(-1);
        Assert.Equal("alpha.txt", viewModel.HighlightedCandidate);
        viewModel.MoveCompletionHighlight(1);
        Assert.Equal("alpine.txt", viewModel.HighlightedCandidate);
        viewModel.MoveCompletionHighlight(1);
        Assert.Equal("alpine.txt", viewModel.HighlightedCandidate);
        viewModel.MoveCompletionHighlight(-1);
        Assert.Equal("alpha.txt", viewModel.HighlightedCandidate);
        viewModel.MoveCompletionHighlight(-1);
        Assert.Equal("alpha.txt", viewModel.HighlightedCandidate);

        viewModel.MoveCompletionHighlight(1);
        viewModel.AcceptHighlightedCompletion();

        Assert.Equal("cat alpine.txt ", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);
        Assert.Empty(viewModel.CompletionCandidates);
        Assert.Null(viewModel.HighlightedCandidate);
        Assert.Single(viewModel.Lines);
    }

    [Fact]
    public async Task CompleteAsync_AcceptingDirectoryCandidateAfterEmptyToken_OmitsTrailingSpace()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();
        viewModel.Input = "ls ";
        Assert.True(await viewModel.CompleteAsync());

        viewModel.AcceptCompletion("scripts/");

        Assert.Equal("ls scripts/", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);
    }

    [Fact]
    public async Task Popup_WhenInputChangesOrCloses_ClosesWithoutChangingAcceptedCandidateState()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();
        viewModel.Input = "ls ";
        Assert.True(await viewModel.CompleteAsync());
        Assert.True(viewModel.IsCompletionOpen);

        viewModel.Input = "ls n";

        Assert.False(viewModel.IsCompletionOpen);
        Assert.Empty(viewModel.CompletionCandidates);
        Assert.Null(viewModel.HighlightedCandidate);

        viewModel.Input = "ls ";
        Assert.True(await viewModel.CompleteAsync());
        viewModel.CloseCompletion();

        Assert.Equal("ls ", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);
        Assert.Empty(viewModel.CompletionCandidates);
        Assert.Null(viewModel.HighlightedCandidate);
    }

    [Fact]
    public async Task ClearInput_WhenCompletionPopupIsOpen_ClosesPopupAndClearsInput()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        using var viewModel = host.CreateViewModel();
        viewModel.Input = string.Empty;
        Assert.True(await viewModel.CompleteAsync());
        Assert.True(viewModel.IsCompletionOpen);

        viewModel.ClearInput();

        Assert.Equal(string.Empty, viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);
        Assert.Empty(viewModel.CompletionCandidates);
        Assert.Null(viewModel.HighlightedCandidate);
    }

    [Fact]
    public async Task CompleteAsync_WhenInputChangesWhilePending_IgnoresStaleResult()
    {
        var provider = new PendingCompletionProvider();
        using var viewModel = CreatePendingViewModel(provider, new FakeTerminal());
        viewModel.Input = "slow ";
        var pending = viewModel.CompleteAsync();

        viewModel.Input = "changed";
        provider.Completion.SetResult(["alpha", "alpine"]);

        Assert.False(await pending);
        Assert.Equal("changed", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);
        Assert.Empty(viewModel.CompletionCandidates);
    }

    [Fact]
    public async Task CompleteAsync_WhenClosedWhilePending_IgnoresStaleResult()
    {
        var provider = new PendingCompletionProvider();
        using var viewModel = CreatePendingViewModel(provider, new FakeTerminal());
        viewModel.Input = "slow ";
        var pending = viewModel.CompleteAsync();

        viewModel.CloseCompletion();
        provider.Completion.SetResult(["alpha", "alpine"]);

        Assert.False(await pending);
        Assert.Equal("slow ", viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);
    }

    [Fact]
    public async Task CompleteAsync_WhenSubmittedWhilePending_IgnoresStaleResult()
    {
        var provider = new PendingCompletionProvider();
        var terminal = new FakeTerminal();
        using var viewModel = CreatePendingViewModel(provider, terminal);
        viewModel.Input = "slow ";
        var pending = viewModel.CompleteAsync();

        await viewModel.SubmitCommand.ExecuteAsync(null);
        provider.Completion.SetResult(["alpha", "alpine"]);

        Assert.False(await pending);
        Assert.Equal(string.Empty, viewModel.Input);
        Assert.False(viewModel.IsCompletionOpen);
        Assert.Equal(["slow "], terminal.ExecutedInputs);
    }

    private static async Task WriteFileAsync(TerminalTestHost host, string path)
    {
        var result = await host.Game.SendAsync(new WriteFileCommand(path, "content"), Actor.Terminal, TestCancellation);
        Assert.True(result.IsSuccess, result.Message);
    }

    private static async Task SendHackAsync(TerminalTestHost host, Actor actor)
    {
        var result = await host.Game.SendAsync(new HackCommand(), actor, TestCancellation);
        Assert.True(result.IsSuccess, result.Message);
    }

    private static TerminalViewModel CreatePendingViewModel(
        PendingCompletionProvider provider,
        FakeTerminal terminal)
    {
        var catalog = new TerminalCommandCatalog(
        [
            new TerminalCommandDescriptor(
                "slow",
                "  slow",
                static () => true,
                static (_, _) => Task.FromResult<IReadOnlyList<TerminalEntry>>([]),
                [new TerminalArgumentCompletion(provider)])
        ]);
        return new TerminalViewModel(
            new FakeGame(),
            terminal,
            new ImmediateDispatcher(),
            catalog,
            new TerminalCompletionContext(new FakeGame()));
    }

    private sealed class PendingCompletionProvider : ITerminalCompletionProvider
    {
        public TaskCompletionSource<IReadOnlyList<string>> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyList<string>> GetCandidatesAsync(
            TerminalCompletionContext context,
            TerminalCompletionRequest request,
            CancellationToken cancellationToken) =>
            Completion.Task;
    }
}

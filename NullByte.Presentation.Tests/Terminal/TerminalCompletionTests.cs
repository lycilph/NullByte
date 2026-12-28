using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Programs;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class TerminalCompletionTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void ArgumentCompletion_CommandPosition_OffersAvailableCommandNamesOnly()
    {
        using var locked = TerminalTestHost.Create(connectUnlocked: false);
        using var unlocked = TerminalTestHost.Create(connectUnlocked: true);

        Assert.DoesNotContain("connect", locked.Catalog.GetCompletionCommandNames());
        Assert.Contains("connect", unlocked.Catalog.GetCompletionCommandNames());
        Assert.DoesNotContain("save", unlocked.Catalog.GetCompletionCommandNames());
        Assert.DoesNotContain("load", unlocked.Catalog.GetCompletionCommandNames());
        var sorted = unlocked.Catalog.GetCompletionCommandNames()
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(name => name, StringComparer.Ordinal);
        Assert.Equal(sorted, unlocked.Catalog.GetCompletionCommandNames());
    }

    [Fact]
    public async Task ArgumentCompletion_Connect_ReturnsDiscoveredAdjacentServersExcludingCurrent()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);

        Assert.Empty(await host.CandidatesAsync("connect"));
        await host.Game.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        Assert.Equal(
            ["campus-wifi", "kiosk-04", "mill-office", "n00dles"],
            await host.CandidatesAsync("connect"));

        await host.Game.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, TestCancellation);
        await host.Game.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        var remote = await host.CandidatesAsync("connect");
        Assert.Equal(["foodnstuff", "home"], remote);
        Assert.DoesNotContain("n00dles", remote);
    }

    [Fact]
    public async Task ArgumentCompletion_ConnectWhenLocked_ReturnsNoCandidates()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: false);
        var descriptor = host.Catalog.Find("connect");
        Assert.NotNull(descriptor);

        var candidates = await descriptor.GetArgumentCandidatesAsync(
            host.Context,
            [],
            0,
            string.Empty,
            TestCancellation);

        Assert.Empty(candidates);
    }

    [Fact]
    public async Task ArgumentCompletion_Cancel_ReturnsOnlyActiveTerminalOwnedOperationIds()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);
        await host.Game.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        await host.Game.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, TestCancellation);
        await HostSendHackAsync(host, Actor.Terminal);
        await HostSendHackAsync(host, Actor.Terminal);
        await HostSendHackAsync(host, Actor.Script("script-1"));

        var candidates = await host.CandidatesAsync("cancel");

        Assert.Equal(["1", "2"], candidates);
    }

    [Fact]
    public async Task ArgumentCompletion_PathCommands_ResolveRelativeDirectoriesAndApplyDirectoryRules()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);

        Assert.Equal(["notes/", "scripts/"], await host.CandidatesAsync("ls"));
        Assert.Equal(["notes/", "scripts/"], await host.CandidatesAsync("cd"));
        foreach (var command in new[] { "cat", "mkdir", "write" })
            Assert.Equal(["notes/", "readme.txt", "scripts/"], await host.CandidatesAsync(command));
        foreach (var command in new[] { "run", "mem" })
        {
            Assert.Equal(["notes/", "readme.txt", "scripts/"], await host.CandidatesAsync(command));
            Assert.Equal(["notes/boot.txt"], await host.CandidatesAsync(command, token: "notes/"));
            Assert.Empty(await host.CandidatesAsync(command, argumentIndex: 1, preceding: ["readme.txt"]));
        }

        Assert.Equal(["notes/boot.txt"], await host.CandidatesAsync("cat", token: "notes/"));
        Assert.Empty(await host.CandidatesAsync("cd", token: "notes/"));
        Assert.Equal(["/readme.txt"], await host.CandidatesAsync("cat", token: "/re"));

        await host.Game.SendAsync(new ChangeDirectoryCommand("notes"), Actor.Terminal, TestCancellation);
        Assert.Equal(["boot.txt"], await host.CandidatesAsync("cat"));
        Assert.Equal(["../notes/", "../readme.txt", "../scripts/"], await host.CandidatesAsync("cat", token: "../"));
        Assert.Equal(["./boot.txt"], await host.CandidatesAsync("cat", token: "./"));
    }

    [Fact]
    public async Task ArgumentCompletion_Rm_OffersOptionsAndPathsAndPathsAfterOption()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);

        Assert.Equal(
            ["--recursive", "-r", "notes/", "readme.txt", "scripts/"],
            await host.CandidatesAsync("rm"));
        Assert.Equal(
            ["--recursive", "-r"],
            await host.CandidatesAsync("rm", token: "-"));
        Assert.Equal(
            ["notes/", "readme.txt", "scripts/"],
            await host.CandidatesAsync("rm", argumentIndex: 1, preceding: ["-r"]));
        Assert.Equal(
            ["notes/", "readme.txt", "scripts/"],
            await host.CandidatesAsync("rm", argumentIndex: 1, preceding: ["--recursive"]));
        Assert.Empty(await host.CandidatesAsync("rm", argumentIndex: 1, preceding: ["notes"]));
    }

    [Fact]
    public async Task ArgumentCompletion_FreeFormAndUnsupportedPositions_ReturnNoCandidates()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);

        Assert.Empty(await host.CandidatesAsync("hack", token: "2"));
        Assert.Empty(await host.CandidatesAsync("speed", token: "1"));
        Assert.Empty(await host.CandidatesAsync("write", argumentIndex: 1, preceding: ["readme.txt"], token: "text"));
        Assert.Empty(await host.CandidatesAsync("ls", argumentIndex: 1, preceding: ["notes"]));
        Assert.Empty(await host.CandidatesAsync("connect", argumentIndex: 1, preceding: ["n00dles"]));
        Assert.Empty(await host.CandidatesAsync("cancel", argumentIndex: 1, preceding: ["1"]));
    }

    [Fact]
    public async Task ArgumentCompletion_SaveAndLoad_ReturnOnlyExistingValidSlots()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "slot-2.json"), "{}", TestCancellation);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "slot-1.json"), "{}", TestCancellation);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "autosave.json"), "{}", TestCancellation);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "bad!.json"), "{}", TestCancellation);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, ".slot-1.guid.tmp"), "{}", TestCancellation);
        var saves = new SaveGameService(
            directory.Path,
            snapshot => throw new InvalidOperationException("Slot listing must not load saves."));
        using var host = TerminalTestHost.Create(connectUnlocked: true, useSession: true, saves: saves);

        Assert.Equal(["slot-1", "slot-2"], await host.CandidatesAsync("save"));
        Assert.Equal(["autosave", "slot-1", "slot-2"], await host.CandidatesAsync("load"));
    }

    [Fact]
    public async Task ArgumentCompletion_Study_ReturnsCoursesAndEligibleFacilities()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);

        Assert.Equal(["algorithms", "computer-science", "leadership", "management"], await host.CandidatesAsync("study"));
        Assert.Equal(
            ["rothman-university", "summit-university"],
            await host.CandidatesAsync("study", argumentIndex: 1, preceding: ["algorithms"]));
        Assert.Equal(
            ["rothman-university"],
            await host.CandidatesAsync("study", argumentIndex: 1, preceding: ["computer-science"]));
        Assert.Equal(
            ["rothman-university"],
            await host.CandidatesAsync("study", argumentIndex: 1, preceding: ["Computer Science"]));
        Assert.Empty(await host.CandidatesAsync("study", argumentIndex: 1, preceding: ["missing"]));
        Assert.Empty(await host.CandidatesAsync(
            "study",
            argumentIndex: 2,
            preceding: ["algorithms", "rothman-university"]));
    }

    [Fact]
    public async Task ArgumentCompletion_StudyWhenCatalogEmpty_ReturnsNoCandidates()
    {
        using var host = TerminalTestHost.Create(
            connectUnlocked: true,
            setup: TestSetup.Starter with
            {
                Content = new NullByte.Core.Content.GameContent()
            });

        Assert.Empty(await host.CandidatesAsync("study"));
        Assert.Empty(await host.CandidatesAsync("study", argumentIndex: 1, preceding: ["algorithms"]));
    }

    [Fact]
    public async Task ArgumentCompletion_CompanyAndCrime_ReturnCatalogCandidates()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);

        Assert.Equal(["apply", "work"], await host.CandidatesAsync("company"));
        Assert.Equal(
            ["ironclad-systems", "meridian-dynamics", "pixelworks"],
            await host.CandidatesAsync("company", argumentIndex: 1, preceding: ["apply"]));
        Assert.Equal(
            ["ironclad-systems", "meridian-dynamics", "pixelworks"],
            await host.CandidatesAsync("company", argumentIndex: 1, preceding: ["work"]));
        Assert.Equal(
            ["security", "software"],
            await host.CandidatesAsync("company", argumentIndex: 2, preceding: ["apply", "pixelworks"]));
        Assert.Equal(
            ["deal-drugs", "grand-theft-auto", "larceny", "mug", "rob-store", "shoplift"],
            await host.CandidatesAsync("crime"));
    }

    [Fact]
    public async Task ArgumentCompletion_SaveWhenDirectoryMissing_ReturnsNoCandidates()
    {
        using var directory = new TemporaryDirectory();
        var missing = Path.Combine(directory.Path, "missing");
        var saves = new SaveGameService(
            missing,
            snapshot => throw new InvalidOperationException("Slot listing must not load saves."));
        using var host = TerminalTestHost.Create(connectUnlocked: true, useSession: true, saves: saves);

        Assert.Empty(await host.CandidatesAsync("save"));
    }

    [Fact]
    public async Task ArgumentCompletion_Analyze_OffersAllDiscoveredServers()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);

        Assert.Equal(["home"], await host.CandidatesAsync("analyze"));
        await host.Game.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        Assert.Equal(
            ["campus-wifi", "home", "kiosk-04", "mill-office", "n00dles"],
            await host.CandidatesAsync("analyze"));
        await host.Game.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, TestCancellation);
        await host.Game.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        Assert.Equal(
            ["campus-wifi", "foodnstuff", "home", "kiosk-04", "mill-office", "n00dles"],
            await host.CandidatesAsync("analyze"));
    }

    [Fact]
    public async Task ArgumentCompletion_ProgramsAndOpenPort_UseCatalogAndCurrentServerPorts()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);

        Assert.Equal(["buy"], await host.CandidatesAsync("programs"));
        Assert.Equal(
            ["brutessh", "ftpcrack", "httpworm", "network-map", "nuke", "relaysmtp", "sqlinject"],
            await host.CandidatesAsync("programs", argumentIndex: 1, preceding: ["buy"]));
        Assert.Empty(await host.CandidatesAsync("openport"));
        await host.Game.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        await host.Game.SendAsync(new ConnectCommand("kiosk-04"), Actor.Terminal, TestCancellation);
        Assert.Equal(["ssh"], await host.CandidatesAsync("openport"));
        await host.Game.SendAsync(new EarnMoneyCommand(1_000m), Actor.Terminal, TestCancellation);
        await host.Game.SendAsync(new PurchaseProgramCommand("brutessh"), Actor.Terminal, TestCancellation);
        await host.Game.SendAsync(new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal, TestCancellation);
        Assert.Empty(await host.CandidatesAsync("openport"));
    }

    private static async Task HostSendHackAsync(TerminalTestHost host, Actor actor)
    {
        var result = await host.Game.SendAsync(new HackCommand(), actor, TestCancellation);
        Assert.True(result.IsSuccess, result.Message);
    }

}

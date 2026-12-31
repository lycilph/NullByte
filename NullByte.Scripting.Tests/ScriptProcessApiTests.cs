using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Scripting.Tests.Infrastructure;

namespace NullByte.Scripting.Tests;

public sealed class ScriptProcessApiTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StartAsync_ProcessApi_RunsExecInspectsAndKillsChildren()
    {
        var time = new FakeTimeProvider();
        var setup = TestSetup.Starter with
        {
            RandomSeed = 0,
            Mode = NullByte.Core.Gameplay.GameMode.Freeplay,
            Servers =
            [
                .. TestSetup.Starter.Servers.Select(server =>
                    server.Hostname == "home" ? server with { RamGb = 32d } : server)
            ]
        };
        using var game = TestRuntime.Create(time, setup);
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/child.cs",
            """
            nb.Print($"child-run:{args[0]}");
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """,
            Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/parent.cs",
            """
            var child = await nb.Process.RunAsync("scripts/child.cs", "a");
            nb.Print($"child:{child}");
            nb.Print($"running:{await nb.Process.ScriptRunningAsync("scripts/child.cs")}");
            var ram = await nb.Process.GetScriptRamAsync("scripts/child.cs");
            nb.Print($"ram:{ram > 0}");
            nb.Print($"missing:{await nb.Process.RunAsync("scripts/missing.cs")}");
            try { await nb.Process.ExecAsync("scripts/child.cs", ""); }
            catch (ScriptApiException exception) { nb.Print($"execBad:{exception.Code}"); }
            var exec = await nb.Process.ExecAsync("scripts/child.cs", "home", "b");
            nb.Print($"exec:{exec}");
            var ps = await nb.Process.PsAsync();
            nb.Print($"ps:{string.Join(",", ps.Select(item => item.Pid).OrderBy(pid => pid))}");
            await nb.SleepAsync(TimeSpan.FromMilliseconds(200));
            nb.Print($"killed:{nb.Process.Kill(child)}");
            nb.Print($"killedAgain:{nb.Process.Kill(child)}");
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """,
            Cancellation);

        var parent = await runtime.StartAsync("home", "scripts/parent.cs", [], 2, Cancellation);

        Assert.True(parent.Succeeded, parent.FailureMessage);
        var childOutput = await notifications.WaitForOutputAsync(
            line => line.StartsWith("child:", StringComparison.Ordinal),
            Cancellation);
        var childPid = int.Parse(childOutput.Line.Split(':')[1], System.Globalization.CultureInfo.InvariantCulture);
        Assert.NotEqual(parent.Pid, childPid);
        await notifications.WaitForOutputAsync("running:True", Cancellation);
        await notifications.WaitForOutputAsync("ram:True", Cancellation);
        await notifications.WaitForOutputAsync("missing:0", Cancellation);
        await notifications.WaitForOutputAsync("execBad:server-not-found", Cancellation);
        var execOutput = await notifications.WaitForOutputAsync(
            line => line.StartsWith("exec:", StringComparison.Ordinal),
            Cancellation);
        var execPid = int.Parse(execOutput.Line.Split(':')[1], System.Globalization.CultureInfo.InvariantCulture);
        Assert.NotEqual(parent.Pid, execPid);
        Assert.NotEqual(childPid, execPid);
        var psOutput = await notifications.WaitForOutputAsync(
            line => line.StartsWith("ps:", StringComparison.Ordinal),
            Cancellation);
        var listedPids = psOutput.Line[3..]
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(text => int.Parse(text, System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();
        Assert.Contains(parent.Pid, listedPids);
        Assert.Contains(childPid, listedPids);
        Assert.Contains(execPid, listedPids);

        var processes = await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation);
        var childProcess = Assert.Single(processes, process => process.Pid == childPid);
        Assert.Equal(2, childProcess.Threads);
        Assert.Equal([parent.Pid], childProcess.AncestorPids);
        var execProcess = Assert.Single(processes, process => process.Pid == execPid);
        Assert.Equal(2, execProcess.Threads);
        Assert.Equal([parent.Pid], execProcess.AncestorPids);
        await ScriptTestHelpers.WaitForScriptOperationAsync(game, parent.Pid, Cancellation);

        await ScriptTestHelpers.AdvanceAsync(game, time, TimeSpan.FromMilliseconds(300), Cancellation);
        await notifications.WaitForOutputAsync("killed:True", Cancellation);
        await notifications.WaitForOutputAsync("killedAgain:False", Cancellation);
        var canceledChild = await notifications.WaitForAsync<ScriptCanceledNotification>(
            item => item.Pid == childPid,
            Cancellation);
        Assert.Equal("scripts/child.cs", canceledChild.Filename);
        await ScriptTestHelpers.WaitUntilAsync(
            () => runtime.ProcessesRunning("home").All(process => process.Pid != childPid),
            Cancellation,
            "killed child removal");
        var remaining = await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation);
        Assert.Equal(2, remaining.Length);
        Assert.DoesNotContain(remaining, process => process.Pid == childPid);

        Assert.Equal(2, await runtime.KillAllAsync(Cancellation));
        await notifications.WaitForCountAsync<ScriptCanceledNotification>(3, Cancellation);
        await ScriptTestHelpers.WaitUntilAsync(
            () => runtime.ProcessesRunning("home").Count == 0 && runtime.GetUsedRam("home") == 0d,
            Cancellation,
            "all process cleanup");
        Assert.Empty(await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation));
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
    }

    [Fact]
    public async Task StartAsync_ServerActions_UseProcessHostAndThreadMinimum()
    {
        var time = new FakeTimeProvider();
        using var game = TestRuntime.Create(time);
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.ScanAsync(game, Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/grow.cs",
            """
            try { await nb.Server.GrowAsync("n00dles", 0); }
            catch (ScriptApiException exception) { nb.Print($"threads:{exception.Code}"); }
            var grow = await nb.Server.GrowAsync("n00dles", 1);
            nb.Print($"grow:{grow.Hostname}");
            """,
            Cancellation);

        var started = await runtime.StartAsync("home", "scripts/grow.cs", [], 2, Cancellation);

        Assert.True(started.Succeeded, started.FailureMessage);
        await notifications.WaitForOutputAsync("threads:invalid-threads", Cancellation);
        await ScriptTestHelpers.WaitUntilAsync(
            () => !game.Current.Operations.Active.IsDefaultOrEmpty,
            Cancellation,
            "grow operation");
        var active = Assert.Single(game.Current.Operations.Active);
        Assert.Equal("grow", active.Type);
        Assert.Equal("n00dles", active.TargetHostname);
        Assert.Equal(2, active.Threads);
        Assert.Equal(Actor.Script($"process-{started.Pid}"), active.Owner);
        Assert.Equal("home", game.Current.Player.CurrentServer);

        await ScriptTestHelpers.AdvanceAsync(
            game,
            time,
            active.Duration + TimeSpan.FromMilliseconds(100),
            Cancellation);
        await notifications.WaitForOutputAsync("grow:n00dles", Cancellation);
        Assert.Equal("home", game.Current.Player.CurrentServer);
        await ScriptTestHelpers.WaitUntilAsync(
            () => runtime.ProcessesRunning("home").Count == 0,
            Cancellation,
            "grow process completion");
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
    }

    [Fact]
    public async Task StartAsync_CloudHostRename_KeepsDefaultTargetingAndProcessQueries()
    {
        var time = new FakeTimeProvider();
        using var game = TestRuntime.Create(time);
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.EarnMoneyAsync(game, 500_000m, Cancellation);
        var purchase = await game.SendAsync(
            new PurchaseCloudServerCommand("cloud-one", 8),
            Actor.System,
            Cancellation);
        Assert.True(purchase.IsSuccess, purchase.Message);
        var cloudId = purchase.Value!.ServerId;
        Assert.True((await game.SendAsync(
            new WriteServerFileCommand(
                cloudId,
                "scripts/rename.cs",
                """
                var renamed = await nb.Cloud.RenameAsync("cloud-one", "cloud-two");
                nb.Print($"rename:{renamed.Succeeded}:{renamed.Server?.Hostname}");
                nb.Print($"ram:{await nb.Server.GetServerMaxRamAsync()}");
                try { await nb.Server.HackAsync(); }
                catch (ScriptApiException exception) { nb.Print($"hack:{exception.Code}"); }
                var files = await nb.Files.ListAsync();
                nb.Print($"self:{files.Contains("scripts/rename.cs")}");
                var processes = await nb.Process.PsAsync();
                nb.Print($"ps:{processes.Any(item => item.Filename == "scripts/rename.cs")}");
                var child = await nb.Process.RunAsync("scripts/child.cs");
                nb.Print($"child:{child > 0}");
                await nb.SleepAsync(TimeSpan.FromMinutes(1));
                """),
            Actor.System,
            Cancellation)).IsSuccess);
        Assert.True((await game.SendAsync(
            new WriteServerFileCommand(
                cloudId,
                "scripts/child.cs",
                "await nb.SleepAsync(TimeSpan.FromMinutes(1));"),
            Actor.System,
            Cancellation)).IsSuccess);

        var started = await runtime.StartAsync("cloud-one", "scripts/rename.cs", [], 1, Cancellation);

        Assert.True(started.Succeeded, started.FailureMessage);
        await notifications.WaitForOutputAsync("rename:True:cloud-two", Cancellation);
        await notifications.WaitForOutputAsync("ram:8", Cancellation);
        await notifications.WaitForOutputAsync("hack:server-not-hackable", Cancellation);
        await notifications.WaitForOutputAsync("self:True", Cancellation);
        await notifications.WaitForOutputAsync("ps:True", Cancellation);
        await notifications.WaitForOutputAsync("child:True", Cancellation);
        await ScriptTestHelpers.WaitUntilAsync(
            () => runtime.ProcessesRunning("cloud-two").Count == 2,
            Cancellation,
            "renamed cloud server process info");
        Assert.Empty(runtime.ProcessesRunning("cloud-one"));
        Assert.True(runtime.GetUsedRam("cloud-two") > 0d);
        Assert.Equal(0d, runtime.GetUsedRam("cloud-one"));

        await runtime.SuspendAsync(Cancellation);
    }

    [Fact]
    public async Task RunSourceAsync_ServerActionWithoutHost_TargetsPlayerCurrentServer()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var runtime = new ScriptRuntime(game);
        var output = new List<string>();

        var result = await runtime.RunSourceAsync(
            "source-hack",
            """
            try { await nb.Server.HackAsync(threads: 1); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """,
            output.Add,
            Cancellation);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(["server-not-hackable"], output);
    }
}

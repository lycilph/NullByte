using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Views;
using NullByte.Scripting.Compilation;
using NullByte.Scripting.Tests.Infrastructure;

namespace NullByte.Scripting.Tests;

public sealed class ScriptHostTests
{
    private static readonly TimeSpan ScriptTimeout = TimeSpan.FromSeconds(30);

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RunAsync_PrintAndQuery_RoutesThroughCoreAndOutputs()
    {
        using var runtime = TestRuntime.Create(new FakeTimeProvider());
        var host = new ScriptHost(runtime);
        var output = new List<string>();
        const string source = """
            using NullByte.ScriptApi;

            var skills = await nb.Player.GetSkillsAsync();
            nb.Print($"{nb.Player.Money}:{skills.Hacking.Level}");
            """;

        var result = await host.RunAsync("script-query", source, output.Add, TestCancellation);

        Assert.True(result.Succeeded);
        Assert.Equal(ScriptRunStatus.Succeeded, result.Status);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(["0:1"], output);
    }

    [Fact]
    public async Task RunAsync_CompilationError_ReturnsMappedDiagnosticsWithoutExecuting()
    {
        using var runtime = TestRuntime.Create(new FakeTimeProvider());
        var host = new ScriptHost(runtime);
        var output = new List<string>();
        const string source = """
            nb.Print("first");
            this is not valid C#;
            """;

        var result = await host.RunAsync("script-bad", source, output.Add, TestCancellation);

        Assert.Equal(ScriptRunStatus.CompilationFailed, result.Status);
        Assert.Empty(output);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Line == 2 && diagnostic.Message.Length > 0);
    }

    [Fact]
    public async Task RunAsync_WarningDiagnostic_ExecutesAndReportsWarning()
    {
        using var runtime = TestRuntime.Create(new FakeTimeProvider());
        var host = new ScriptHost(runtime);
        var output = new List<string>();
        const string source = """
            #warning keep-going
            nb.Print("ok");
            """;

        var result = await host.RunAsync("script-warning", source, output.Add, TestCancellation);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(["ok"], output);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Id == "CS1030" &&
            diagnostic.Severity == ScriptDiagnosticSeverity.Warning);
    }

    [Fact]
    public async Task RunAsync_HackRejection_SurfacesScriptApiExceptionCode()
    {
        using var runtime = TestRuntime.Create(new FakeTimeProvider());
        var host = new ScriptHost(runtime);
        var output = new List<string>();
        const string source = """
            using NullByte.ScriptApi;

            try
            {
                await nb.Server.HackAsync(threads: 1);
            }
            catch (ScriptApiException exception)
            {
                nb.Print(exception.Code);
            }
            """;

        var result = await host.RunAsync("script-rejected", source, output.Add, TestCancellation);

        Assert.True(result.Succeeded);
        Assert.Equal(["server-not-hackable"], output);
    }

    [Fact]
    public async Task RunAsync_UncaughtScriptApiException_ReturnsFailedWithCode()
    {
        using var runtime = TestRuntime.Create(new FakeTimeProvider());
        var host = new ScriptHost(runtime);

        var result = await host.RunAsync(
            "script-failed",
            "using NullByte.ScriptApi; await nb.Server.HackAsync(threads: 1);",
            _ => { },
            TestCancellation);

        Assert.Equal(ScriptRunStatus.Failed, result.Status);
        Assert.Contains("server-not-hackable", result.Error, StringComparison.Ordinal);
        Assert.Contains("cannot be hacked", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_RuntimeException_ReturnsFailedWithMessage()
    {
        using var runtime = TestRuntime.Create(new FakeTimeProvider());
        var host = new ScriptHost(runtime);

        var result = await host.RunAsync(
            "script-throw",
            "throw new InvalidOperationException(\"boom\");",
            _ => { },
            TestCancellation);

        Assert.Equal(ScriptRunStatus.Failed, result.Status);
        Assert.Contains("boom", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_CalledOnSynchronizationContext_RunsScriptOffCallerThread()
    {
        using var runtime = TestRuntime.Create(new FakeTimeProvider());
        var host = new ScriptHost(runtime);
        const string source = """
            nb.Print($"{SynchronizationContext.Current is null}");
            """;
        var execution = new TaskCompletionSource<(int CallerThreadId, ScriptRunResult Result, int OutputThreadId, string Output)>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var callerThread = new Thread(() =>
        {
            var callerThreadId = Environment.CurrentManagedThreadId;
            var outputThreadId = 0;
            var output = string.Empty;
            SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());

            try
            {
                var result = host.RunAsync(
                        "script-thread",
                        source,
                        line =>
                        {
                            outputThreadId = Environment.CurrentManagedThreadId;
                            output = line;
                        },
                        TestCancellation)
                    .GetAwaiter()
                    .GetResult();
                execution.TrySetResult((callerThreadId, result, outputThreadId, output));
            }
            catch (Exception exception)
            {
                execution.TrySetException(exception);
            }
        })
        {
            IsBackground = true
        };

        callerThread.Start();
        var (callerThreadId, result, outputThreadId, scriptOutput) =
            await execution.Task.WaitAsync(ScriptTimeout, TestCancellation);

        Assert.True(result.Succeeded, result.Error);
        Assert.NotEqual(callerThreadId, outputThreadId);
        Assert.Equal("True", scriptOutput);
    }

    [Fact]
    public async Task RunAsync_Hack_WaitsForCompletionOwnedByScriptActor()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = TestRuntime.Create(fakeTime);
        await ConnectN00dlesAsync(runtime, TestCancellation);
        var host = new ScriptHost(runtime);
        var output = new List<string>();
        const string source = """
            using NullByte.ScriptApi;

            var hack = await nb.Server.HackAsync(threads: 1);
            nb.Print($"{hack.Succeeded}:{hack.Hostname}:{hack.MoneyTransferred > 0}");
            """;

        var run = host.RunAsync("script-hack", source, output.Add, TestCancellation);
        var active = await WaitForActiveOperationAsync(runtime, TestCancellation);
        Assert.Equal(Actor.Script("script-hack"), active.Owner);

        fakeTime.Advance(active.Duration + TimeSpan.FromMilliseconds(50));
        await runtime.QueryAsync(new GetPlayerProfileQuery(), TestCancellation);
        var result = await run.WaitAsync(ScriptTimeout, TestCancellation);

        Assert.True(result.Succeeded);
        Assert.Equal(["True:n00dles:True"], output);
        Assert.Empty(runtime.Current.Operations.Active);
        Assert.True(runtime.Current.Player.Money > 0m);
    }

    [Fact]
    public async Task RunAsync_Grow_WaitsForCompletionOwnedByScriptActor()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = TestRuntime.Create(fakeTime);
        await ConnectN00dlesAsync(runtime, TestCancellation);
        var host = new ScriptHost(runtime);
        var output = new List<string>();
        const string source = """
            using NullByte.ScriptApi;

            var grow = await nb.Server.GrowAsync(threads: 2);
            nb.Print($"{grow.Hostname}:{grow.MoneyGrown > 0}:{grow.SecurityAfter > 0}");
            """;

        var run = host.RunAsync("script-grow", source, output.Add, TestCancellation);
        var active = await WaitForActiveOperationAsync(runtime, TestCancellation);
        Assert.Equal(Actor.Script("script-grow"), active.Owner);
        Assert.Equal("grow", active.Type);
        Assert.Equal(2, active.Threads);

        fakeTime.Advance(active.Duration + TimeSpan.FromMilliseconds(50));
        await runtime.QueryAsync(new GetPlayerProfileQuery(), TestCancellation);
        var result = await run.WaitAsync(ScriptTimeout, TestCancellation);

        Assert.True(result.Succeeded);
        Assert.Equal(["n00dles:True:True"], output);
        Assert.Empty(runtime.Current.Operations.Active);
        Assert.Equal(0m, runtime.Current.Player.Money);
    }

    [Fact]
    public async Task RunAsync_LaunchArgs_ExposedToScriptAndNbArgs()
    {
        using var runtime = TestRuntime.Create(new FakeTimeProvider());
        var host = new ScriptHost(runtime);
        var output = new List<string>();
        const string source = """
            nb.Print($"{string.Join(",", args)}|{string.Join(",", nb.Args)}");
            """;

        var result = await host.RunAsync(
            "script-args",
            source,
            output.Add,
            TestCancellation,
            args: ["one", "two"]);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(["one,two|one,two"], output);
    }

    [Fact]
    public async Task RunAsync_Cancellation_CancelsOperationsOwnedByScript()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = TestRuntime.Create(fakeTime);
        await ConnectN00dlesAsync(runtime, TestCancellation);
        var host = new ScriptHost(runtime);
        var output = new List<string>();
        var canceledEvent = new TaskCompletionSource<OperationCanceled>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var events = runtime.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is OperationCanceled canceled)
                canceledEvent.TrySetResult(canceled);
        });
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation);
        const string source = """
            using NullByte.ScriptApi;

            await nb.Server.HackAsync(threads: 1);
            nb.Print("completed");
            """;

        var run = host.RunAsync("script-cancel", source, output.Add, cancellation.Token);
        var active = await WaitForActiveOperationAsync(runtime, TestCancellation);
        cancellation.Cancel();
        var result = await run.WaitAsync(ScriptTimeout, TestCancellation);

        Assert.Equal(ScriptRunStatus.Canceled, result.Status);
        Assert.Empty(output);
        Assert.Empty(runtime.Current.Operations.Active);
        var canceled = await canceledEvent.Task.WaitAsync(ScriptTimeout, TestCancellation);
        Assert.Equal(active.Id, canceled.OperationId);
        Assert.Equal(Actor.Script("script-cancel"), canceled.Owner);

        fakeTime.Advance(active.Duration + TimeSpan.FromSeconds(1));
        await runtime.QueryAsync(new GetPlayerProfileQuery(), TestCancellation);

        Assert.Equal(0m, runtime.Current.Player.Money);
        Assert.Equal(0d, runtime.Current.Player.HackingExperience);
        Assert.Empty(runtime.Current.Operations.Active);
    }

    private static async Task ConnectN00dlesAsync(IGame game, CancellationToken cancellationToken)
    {
        var scan = await game.SendAsync(new ScanCommand(), Actor.Terminal, cancellationToken);
        Assert.True(scan.IsSuccess);
        var connect = await game.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, cancellationToken);
        Assert.True(connect.IsSuccess);
    }

    private static async Task<OperationView> WaitForActiveOperationAsync(IGame game, CancellationToken cancellationToken)
    {
        var activeOperation = new TaskCompletionSource<OperationView>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = game.Views.Subscribe(view =>
        {
            if (!view.Operations.Active.IsDefaultOrEmpty)
                activeOperation.TrySetResult(view.Operations.Active[0]);
        });
        var current = game.Current;
        if (!current.Operations.Active.IsDefaultOrEmpty)
            activeOperation.TrySetResult(current.Operations.Active[0]);

        return await activeOperation.Task.WaitAsync(ScriptTimeout, cancellationToken);
    }
}

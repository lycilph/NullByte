using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Concurrent;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class ScriptCommandsTests
{
    private static readonly TimeSpan NotificationTimeout = TimeSpan.FromSeconds(30);

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Run_WithArgsAndThreads_StartsFileBackedProcessAndReportsOutput()
    {
        using var host = TerminalTestHost.Create(loopOptions: TerminalTestHost.StepOptions);
        await WriteFileAsync(
            host,
            "scripts/args.cs",
            """
            nb.Print(string.Join("|", args));
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """);
        using var notifications = new NotificationLog(host.Terminal.Notifications);

        var entries = await host.Terminal.ExecuteAsync(
            "run scripts/args.cs -t 2 alpha \"two words\"",
            TestCancellation);

        Assert.Empty(entries);
        var started = await notifications.WaitForAsync(
            entry => entry.Text == "Running scripts/args.cs (PID 1).");
        Assert.Equal(TerminalEntryKind.System, started.Kind);
        var output = await notifications.WaitForAsync(entry => entry.Text == "alpha|two words");
        Assert.Equal(TerminalEntryKind.Output, output.Kind);
        var all = notifications.Entries;
        Assert.True(Array.IndexOf([.. all], started) < Array.IndexOf([.. all], output));

        var process = Assert.Single(
            await GetProcessesAsync(host));
        Assert.Equal(1, process.Pid);
        Assert.Equal("scripts/args.cs", process.Filename);
        Assert.Equal(["alpha", "two words"], process.Args.ToArray());
        Assert.Equal(2, process.Threads);
        Assert.Equal(ScriptProcessState.Running, process.State);
        Assert.Equal(process.RamCost, await GetUsedRamAsync(host), precision: 6);

        await host.Terminal.ExecuteAsync("killall", TestCancellation);
        await notifications.WaitForAsync(entry => entry.Text == "Script 1 (scripts/args.cs) canceled.");
    }

    [Fact]
    public async Task Run_ResolvesPathRelativeToCurrentDirectory()
    {
        using var host = TerminalTestHost.Create(loopOptions: TerminalTestHost.StepOptions);
        await WriteFileAsync(
            host,
            "scripts/relative.cs",
            """
            nb.Print("relative");
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """);
        await host.Terminal.ExecuteAsync("cd scripts", TestCancellation);
        using var notifications = new NotificationLog(host.Terminal.Notifications);

        var entries = await host.Terminal.ExecuteAsync("run relative.cs", TestCancellation);

        Assert.Empty(entries);
        await notifications.WaitForAsync(entry => entry.Text == "Running scripts/relative.cs (PID 1).");
        await notifications.WaitForAsync(entry => entry.Text == "relative");
        await host.Terminal.ExecuteAsync("killall", TestCancellation);
        await notifications.WaitForAsync(entry => entry.Text == "Script 1 (scripts/relative.cs) canceled.");
    }

    [Fact]
    public async Task Run_ParsesThreadsOnlyImmediatelyAfterFilenameAndRejectsInvalidForms()
    {
        using var host = TerminalTestHost.Create(loopOptions: TerminalTestHost.StepOptions);
        await WriteFileAsync(
            host,
            "scripts/parse.cs",
            """
            nb.Print(string.Join("|", args));
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """);
        using var notifications = new NotificationLog(host.Terminal.Notifications);

        Assert.Empty(await host.Terminal.ExecuteAsync("run scripts/parse.cs alpha -t", TestCancellation));
        await notifications.WaitForAsync(entry => entry.Text == "Running scripts/parse.cs (PID 1).");
        await notifications.WaitForAsync(entry => entry.Text == "alpha|-t");
        var first = Assert.Single(
            await GetProcessesAsync(host));
        Assert.Equal(1, first.Threads);
        Assert.Equal(["alpha", "-t"], first.Args.ToArray());

        Assert.Empty(await host.Terminal.ExecuteAsync("run scripts/parse.cs -t 2 -t 3", TestCancellation));
        await notifications.WaitForAsync(entry => entry.Text == "Running scripts/parse.cs (PID 2).");
        await notifications.WaitForAsync(entry => entry.Text == "-t|3");
        var second = (await GetProcessesAsync(host)).Single(process => process.Pid == 2);
        Assert.Equal(2, second.Threads);
        Assert.Equal(["-t", "3"], second.Args.ToArray());

        foreach (var invalid in new[]
                 {
                     "run",
                     "run -t 2",
                     "run scripts/parse.cs -t",
                     "run scripts/parse.cs -t 0",
                     "run scripts/parse.cs -t nope",
                     "run scripts/parse.cs -t 999999999999"
                 })
        {
            var result = await host.Terminal.ExecuteAsync(invalid, TestCancellation);
            var error = Assert.Single(result);
            Assert.Equal(TerminalEntryKind.Error, error.Kind);
            Assert.StartsWith("Usage: run <filename> [-t <threads>] [args...]", error.Text, StringComparison.Ordinal);
        }

        Assert.Equal(
            2,
            (await GetProcessesAsync(host)).Count);
        await host.Terminal.ExecuteAsync("killall", TestCancellation);
        await notifications.WaitForAsync(entry => entry.Text == "Script 1 (scripts/parse.cs) canceled.");
        await notifications.WaitForAsync(entry => entry.Text == "Script 2 (scripts/parse.cs) canceled.");
    }

    [Fact]
    public async Task Run_CompilationError_ReturnsDiagnosticsWithoutStarting()
    {
        using var host = TerminalTestHost.Create(loopOptions: TerminalTestHost.StepOptions);
        await WriteFileAsync(
            host,
            "scripts/bad.cs",
            """
            #include "missing.inc"
            nb.Print("never");
            """);
        using var notifications = new NotificationLog(host.Terminal.Notifications);

        var result = await host.Terminal.ExecuteAsync("run scripts/bad.cs", TestCancellation);

        Assert.Contains(result, entry =>
            entry.Kind == TerminalEntryKind.Error &&
            entry.Text.Contains("Compilation failed", StringComparison.Ordinal));
        Assert.Contains(result, entry =>
            entry.Kind == TerminalEntryKind.Error &&
            entry.Text.Contains("NB1001", StringComparison.Ordinal) &&
            entry.Text.Contains("scripts/bad.cs(1,", StringComparison.Ordinal));
        Assert.DoesNotContain(notifications.Entries, entry => entry.Text.StartsWith("Running ", StringComparison.Ordinal));
        Assert.Empty(await GetProcessesAsync(host));
        Assert.Equal(0d, await GetUsedRamAsync(host));
    }

    [Fact]
    public async Task Run_CompilationWarning_ReportsDiagnosticBeforeOutputAndStillRuns()
    {
        using var host = TerminalTestHost.Create(loopOptions: TerminalTestHost.StepOptions);
        await WriteFileAsync(
            host,
            "scripts/warn.cs",
            """
            #warning keep-going
            nb.Print("warned");
            """);
        using var notifications = new NotificationLog(host.Terminal.Notifications);

        var result = await host.Terminal.ExecuteAsync("run scripts/warn.cs", TestCancellation);

        Assert.Empty(result);
        await notifications.WaitForAsync(entry => entry.Text == "warned");
        var entries = notifications.Entries;
        var startIndex = Array.FindIndex([.. entries], entry =>
            entry.Text == "Running scripts/warn.cs (PID 1).");
        var warningIndex = Array.FindIndex([.. entries], entry =>
            entry.Kind == TerminalEntryKind.Error &&
            entry.Text.Contains("warning CS1030", StringComparison.Ordinal) &&
            entry.Text.Contains("scripts/warn.cs(1,", StringComparison.Ordinal));
        var outputIndex = Array.FindIndex([.. entries], entry => entry.Text == "warned");
        Assert.True(startIndex >= 0);
        Assert.True(warningIndex > startIndex);
        Assert.True(outputIndex > warningIndex);
    }

    [Fact]
    public async Task Run_RuntimeFailure_ReportsProcessIdentityWithoutCompletionNotice()
    {
        using var host = TerminalTestHost.Create(loopOptions: TerminalTestHost.StepOptions);
        await WriteFileAsync(
            host,
            "scripts/fail.cs",
            """
            nb.Print("before-fail");
            throw new InvalidOperationException("boom");
            """);
        using var notifications = new NotificationLog(host.Terminal.Notifications);

        var result = await host.Terminal.ExecuteAsync("run scripts/fail.cs", TestCancellation);

        Assert.Empty(result);
        await notifications.WaitForAsync(entry => entry.Text == "before-fail");
        var failure = await notifications.WaitForAsync(entry =>
            entry.Text.StartsWith("Script 1 (scripts/fail.cs) failed:", StringComparison.Ordinal));
        Assert.Equal(TerminalEntryKind.Error, failure.Kind);
        Assert.Contains("boom", failure.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(notifications.Entries, entry => entry.Text.Contains("canceled", StringComparison.Ordinal));
        Assert.Empty(await GetProcessesAsync(host));
        Assert.Equal(0d, await GetUsedRamAsync(host));
    }

    [Fact]
    public async Task Mem_ReportsScaledRamAndDiagnosticsWithoutLaunching()
    {
        using var host = TerminalTestHost.Create(loopOptions: TerminalTestHost.StepOptions);
        await WriteFileAsync(host, "scripts/print.cs", """nb.Print("x");""");
        await WriteFileAsync(host, "scripts/bad.cs", "this is not valid C#;");

        var single = await host.Terminal.ExecuteAsync("mem scripts/print.cs", TestCancellation);
        Assert.Contains(single, entry =>
            entry.Kind == TerminalEntryKind.Output &&
            entry.Text == "This script requires 1.70GB of RAM to run for 1 thread(s)");

        var scaled = await host.Terminal.ExecuteAsync("mem scripts/print.cs -t 3", TestCancellation);
        Assert.Contains(scaled, entry =>
            entry.Kind == TerminalEntryKind.Output &&
            entry.Text == "This script requires 5.10GB of RAM to run for 3 thread(s)");

        foreach (var invalid in new[]
                 {
                     "mem",
                     "mem -t 2",
                     "mem scripts/print.cs -t",
                     "mem scripts/print.cs -t 0",
                     "mem scripts/print.cs -t nope",
                     "mem scripts/print.cs extra"
                 })
        {
            var result = await host.Terminal.ExecuteAsync(invalid, TestCancellation);
            var error = Assert.Single(result);
            Assert.Equal(TerminalEntryKind.Error, error.Kind);
            Assert.StartsWith("Usage: mem <filename> [-t <threads>]", error.Text, StringComparison.Ordinal);
        }

        var missing = await host.Terminal.ExecuteAsync("mem scripts/missing.cs", TestCancellation);
        Assert.Contains(missing, entry =>
            entry.Kind == TerminalEntryKind.Error &&
            entry.Text.Contains("not found", StringComparison.OrdinalIgnoreCase));

        var invalidScript = await host.Terminal.ExecuteAsync("mem scripts/bad.cs", TestCancellation);
        Assert.Contains(invalidScript, entry =>
            entry.Kind == TerminalEntryKind.Error &&
            entry.Text.Contains("Compilation failed", StringComparison.Ordinal));
        Assert.Contains(invalidScript, entry =>
            entry.Kind == TerminalEntryKind.Error &&
            entry.Text.Contains("CS", StringComparison.Ordinal));

        Assert.Empty(await GetProcessesAsync(host));
        Assert.Equal(0d, await GetUsedRamAsync(host));
    }

    [Fact]
    public async Task FreePsAndKill_ReflectCoreStateAndReportOutcomes()
    {
        using var host = TerminalTestHost.Create(loopOptions: TerminalTestHost.StepOptions);
        await WriteFileAsync(
            host,
            "scripts/run.cs",
            """
            nb.Print(string.Join(" ", args));
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """);
        using var notifications = new NotificationLog(host.Terminal.Notifications);
        Assert.Equal(
            "No scripts are running on home.",
            Assert.Single(await host.Terminal.ExecuteAsync("ps", TestCancellation)).Text);

        Assert.Empty(await host.Terminal.ExecuteAsync(
            "run scripts/run.cs -t 2 hello world",
            TestCancellation));
        await notifications.WaitForAsync(entry => entry.Text == "Running scripts/run.cs (PID 1).");
        await notifications.WaitForAsync(entry => entry.Text == "hello world");

        var free = await host.Terminal.ExecuteAsync("free", TestCancellation);
        Assert.Equal(3, free.Count);
        Assert.StartsWith("Total:", free[0].Text, StringComparison.Ordinal);
        Assert.Contains("8.00GB", free[0].Text, StringComparison.Ordinal);
        Assert.StartsWith("Used:", free[1].Text, StringComparison.Ordinal);
        Assert.Contains("3.60GB", free[1].Text, StringComparison.Ordinal);
        Assert.Contains("45.00%", free[1].Text, StringComparison.Ordinal);
        Assert.StartsWith("Available:", free[2].Text, StringComparison.Ordinal);
        Assert.Contains("4.40GB", free[2].Text, StringComparison.Ordinal);

        var ps = await host.Terminal.ExecuteAsync("ps", TestCancellation);
        Assert.Equal("Scripts running on home:", ps[0].Text);
        Assert.Contains("Filename", ps[1].Text, StringComparison.Ordinal);
        Assert.Contains("PID", ps[1].Text, StringComparison.Ordinal);
        Assert.Contains("Threads", ps[1].Text, StringComparison.Ordinal);
        Assert.Contains("State", ps[1].Text, StringComparison.Ordinal);
        Assert.Contains("Arguments", ps[1].Text, StringComparison.Ordinal);
        var row = ps[2].Text;
        Assert.Contains("scripts/run.cs", row, StringComparison.Ordinal);
        Assert.Contains("Running", row, StringComparison.Ordinal);
        Assert.EndsWith("hello world", row, StringComparison.Ordinal);

        Assert.Contains(
            "Usage: kill <pid>",
            Assert.Single(await host.Terminal.ExecuteAsync("kill", TestCancellation)).Text);
        Assert.Contains(
            "Not a valid pid: [abc]",
            Assert.Single(await host.Terminal.ExecuteAsync("kill abc", TestCancellation)).Text);
        Assert.Contains(
            "Not a valid pid: [-1]",
            Assert.Single(await host.Terminal.ExecuteAsync("kill -1", TestCancellation)).Text);

        var kill = await host.Terminal.ExecuteAsync("kill 1", TestCancellation);
        Assert.Equal("Killing process 1... True", Assert.Single(kill).Text);
        await notifications.WaitForAsync(entry => entry.Text == "Script 1 (scripts/run.cs) canceled.");

        var afterKill = await host.Terminal.ExecuteAsync("free", TestCancellation);
        Assert.Contains("0.00GB", afterKill[1].Text, StringComparison.Ordinal);
        Assert.Equal(
            "No scripts are running on home.",
            Assert.Single(await host.Terminal.ExecuteAsync("ps", TestCancellation)).Text);
        Assert.Equal(
            "Killing process 1... False",
            Assert.Single(await host.Terminal.ExecuteAsync("kill 1", TestCancellation)).Text);
        Assert.Equal(
            "Killing process 0... False",
            Assert.Single(await host.Terminal.ExecuteAsync("kill 0", TestCancellation)).Text);
    }

    [Fact]
    public async Task KillAll_TerminatesEveryRunningScriptAndReportsCount()
    {
        using var host = TerminalTestHost.Create(loopOptions: TerminalTestHost.StepOptions);
        await WriteFileAsync(
            host,
            "scripts/wait.cs",
            """
            nb.Print($"ready:{args[0]}");
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """);
        using var notifications = new NotificationLog(host.Terminal.Notifications);
        Assert.Empty(await host.Terminal.ExecuteAsync("run scripts/wait.cs one", TestCancellation));
        Assert.Empty(await host.Terminal.ExecuteAsync("run scripts/wait.cs two", TestCancellation));
        await notifications.WaitForAsync(entry => entry.Text == "Running scripts/wait.cs (PID 1).");
        await notifications.WaitForAsync(entry => entry.Text == "Running scripts/wait.cs (PID 2).");
        await notifications.WaitForAsync(entry => entry.Text == "ready:one");
        await notifications.WaitForAsync(entry => entry.Text == "ready:two");
        Assert.Equal(
            2,
            (await host.Terminal.ExecuteAsync("ps", TestCancellation)).Count - 2);

        var killAll = await host.Terminal.ExecuteAsync("killall", TestCancellation);
        Assert.Equal("Killing all processes... [2 processes killed]", Assert.Single(killAll).Text);
        await notifications.WaitForAsync(entry => entry.Text == "Script 1 (scripts/wait.cs) canceled.");
        await notifications.WaitForAsync(entry => entry.Text == "Script 2 (scripts/wait.cs) canceled.");
        Assert.Equal(0d, await GetUsedRamAsync(host));
        Assert.Equal(
            "No scripts are running on home.",
            Assert.Single(await host.Terminal.ExecuteAsync("ps", TestCancellation)).Text);
        Assert.Equal(
            "Killing all processes... [0 processes killed]",
            Assert.Single(await host.Terminal.ExecuteAsync("killall", TestCancellation)).Text);
        Assert.DoesNotContain(notifications.Entries, entry => entry.Text.Contains("canceled", StringComparison.Ordinal) && entry.Kind == TerminalEntryKind.Error);
        Assert.Contains(
            "Usage: killall",
            Assert.Single(await host.Terminal.ExecuteAsync("killall extra", TestCancellation)).Text);
    }

    [Fact]
    public async Task KillCompletion_OffersRunningProcessIds()
    {
        using var host = TerminalTestHost.Create(loopOptions: TerminalTestHost.StepOptions);
        await WriteFileAsync(
            host,
            "scripts/wait.cs",
            """await nb.SleepAsync(TimeSpan.FromMinutes(1));""");
        using var notifications = new NotificationLog(host.Terminal.Notifications);
        Assert.Empty(await host.CandidatesAsync("kill"));

        Assert.Empty(await host.Terminal.ExecuteAsync("run scripts/wait.cs", TestCancellation));
        Assert.Empty(await host.Terminal.ExecuteAsync("run scripts/wait.cs", TestCancellation));
        await notifications.WaitForAsync(entry => entry.Text == "Running scripts/wait.cs (PID 1).");
        await notifications.WaitForAsync(entry => entry.Text == "Running scripts/wait.cs (PID 2).");

        Assert.Equal(["1", "2"], await host.CandidatesAsync("kill"));

        await host.Terminal.ExecuteAsync("killall", TestCancellation);
        await notifications.WaitForAsync(entry => entry.Text == "Script 1 (scripts/wait.cs) canceled.");
        await notifications.WaitForAsync(entry => entry.Text == "Script 2 (scripts/wait.cs) canceled.");
        Assert.Empty(await host.CandidatesAsync("kill"));
    }

    private static async Task<IReadOnlyList<ScriptProcessInfo>> GetProcessesAsync(TerminalTestHost host)
    {
        var details = await host.Game.QueryAsync(new GetServerDetailsQuery("home"), TestCancellation);
        Assert.NotNull(details);
        return await host.Game.QueryAsync(new GetScriptProcessesQuery(details.ServerId), TestCancellation);
    }

    private static async Task<double> GetUsedRamAsync(TerminalTestHost host)
    {
        var details = await host.Game.QueryAsync(new GetServerDetailsQuery("home"), TestCancellation);
        Assert.NotNull(details);
        return await host.Game.QueryAsync(new GetServerUsedRamQuery(details.ServerId), TestCancellation);
    }
    private static async Task WriteFileAsync(TerminalTestHost host, string path, string content)
    {
        var result = await host.Game.SendAsync(
            new WriteFileCommand(path, content),
            Actor.Terminal,
            TestCancellation);
        Assert.True(result.IsSuccess, result.Message);
    }

    private sealed class NotificationLog : IDisposable
    {
        private readonly ConcurrentQueue<TerminalEntry> entries = new();
        private readonly List<(Func<TerminalEntry, bool> Predicate, TaskCompletionSource<TerminalEntry> Completion)> waiters = [];
        private readonly Lock gate = new();
        private readonly IDisposable subscription;

        public NotificationLog(IObservable<TerminalEntry> notifications)
        {
            subscription = notifications.Subscribe(OnNext);
        }

        public IReadOnlyList<TerminalEntry> Entries => entries.ToArray();

        public Task<TerminalEntry> WaitForAsync(Func<TerminalEntry, bool> predicate)
        {
            lock (gate)
            {
                foreach (var entry in entries)
                {
                    if (predicate(entry))
                        return Task.FromResult(entry);
                }

                var completion = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
                waiters.Add((predicate, completion));
                return completion.Task;
            }
        }

        public void Dispose() => subscription.Dispose();

        private void OnNext(TerminalEntry entry)
        {
            entries.Enqueue(entry);
            lock (gate)
            {
                for (var index = waiters.Count - 1; index >= 0; index--)
                {
                    var waiter = waiters[index];
                    if (!waiter.Predicate(entry))
                        continue;

                    waiters.RemoveAt(index);
                    waiter.Completion.TrySetResult(entry);
                }
            }
        }
    }
}

using NullByte.ConsoleUI.Terminal;
using NullByte.Core.Domain;
using NullByte.ConsoleUI.Terminal.TabCompletion;
using NullByte.Core.Formulas;
using NullByte.Core.Programs;
using NullByte.Core.Services;
using NullByte.Core.Time;

namespace NullByte.ConsoleUI.Commands.Groups;

public sealed class ActionCommands(Player player, IGameClock clock, ServerOperationFormulas serverOperationFormulas, ServerActions serverActions, NetworkService networkService, IGameTerminal terminal) : ICommandGroup
{
    public void Register(CommandRegistry registry)
    {
        registry.Register(
            new CommandDefinition(
                "nuke",
                "nuke",
                "Gain root access to current server.",
                NukeAsync));

        registry.Register(
            new CommandDefinition(
                "openport",
                "openport <port|all>",
                "Open a port on the current server, using the matching program from the dark web.",
                OpenPortAsync)
            {
                MinArgs = 1,
                MaxArgs = 1,
                Completions = [new ArgumentCompletion { ArgumentIndex = 0, Values = [.. PortCatalog.All.Select(port => port.Id), "all"] }]
            });

        registry.Register(
            new CommandDefinition(
                "backdoor",
                "backdoor",
                "Install a backdoor on the current server, so you can connect to it directly from anywhere.",
                BackdoorAsync));

        registry.Register(
            new CommandDefinition(
                "hack",
                "hack",
                "Attempt to steal money.",
                HackAsync));

        registry.Register(
            new CommandDefinition(
                "grow",
                "grow",
                "Increase server money.",
                GrowAsync));

        registry.Register(
            new CommandDefinition(
                "weaken",
                "weaken",
                "Reduce server security.",
                WeakenAsync));
    }

    private Task NukeAsync(IReadOnlyList<string> arguments)
    {
        var server = networkService.GetCurrentServer();
        var result = serverActions.Nuke(server.Hostname);

        terminal.WriteLine(result.Succeeded
            ? $"Root access gained on {server.Hostname}."
            : result.FailureMessage);

        return Task.CompletedTask;
    }

    private Task OpenPortAsync(IReadOnlyList<string> arguments)
    {
        var server = networkService.GetCurrentServer();

        if (string.Equals(arguments[0], "all", StringComparison.OrdinalIgnoreCase))
        {
            var opened = serverActions.OpenAvailablePorts(server.Hostname);

            foreach (var result in opened)
                terminal.WriteLine($"Opened the {PortName(result.Port)} port on {server.Hostname}.");

            var missing = server.Ports
                .Where(id => !server.IsPortOpen(id))
                .Select(PortName)
                .ToArray();

            if (opened.Count == 0 && server.Ports.Count == 0)
                terminal.WriteLine($"{server.Hostname} exposes no ports.");
            else if (opened.Count == 0 && missing.Length == 0)
                terminal.WriteLine($"Every port on {server.Hostname} is already open.");
            else if (missing.Length > 0)
                terminal.WriteLine($"Still closed (no program for them): {string.Join(", ", missing)}.");

            return Task.CompletedTask;
        }

        var single = serverActions.OpenPort(server.Hostname, arguments[0]);

        terminal.WriteLine(single.Succeeded
            ? $"Opened the {PortName(single.Port)} port on {server.Hostname}."
            : single.FailureMessage);

        return Task.CompletedTask;
    }

    private static string PortName(string portId)
        => PortCatalog.TryGet(portId, out var port) && port is not null ? port.Name : portId;

    private async Task BackdoorAsync(IReadOnlyList<string> arguments)
    {
        var server = networkService.GetCurrentServer();
        var duration = serverOperationFormulas.CalculateBackdoorDuration(player, server);
        var result = await RunCancelableActionAsync(
            $"Installing backdoor on {server.Hostname}",
            duration,
            cancellationToken => serverActions.BackdoorAsync(server.Hostname, cancellationToken));

        if (result is null)
            return;

        if (result.Succeeded)
        {
            terminal.WriteLine($"Backdoor installed on {server.Hostname}. You can now connect to it directly.");
            terminal.WriteLine($"Completed in {result.Duration.TotalSeconds:F1} game seconds.");
        }
        else
        {
            terminal.WriteLine(result.FailureMessage);
        }
    }

    private async Task HackAsync(IReadOnlyList<string> arguments)
    {
        var server = networkService.GetCurrentServer();
        var duration = serverOperationFormulas.CalculateHackDuration(player, server);
        var result = await RunCancelableActionAsync(
            $"Hacking {server.Hostname}",
            duration,
            cancellationToken => serverActions.HackAsync(server.Hostname, threads: 1, cancellationToken));

        if (result is null)
            return;

        if (result.Succeeded)
            terminal.WriteLine($"Hack succeeded. Stole ${result.MoneyStolen:N2}.");
        else
            terminal.WriteLine(result.FailureMessage);

        terminal.WriteLine($"Experience gained: {result.ExperienceGained:N2}");
        terminal.WriteLine($"Security increased by {result.SecurityIncrease:F3}.");
        terminal.WriteLine($"Completed in {result.Duration.TotalSeconds:F1} game seconds.");
    }

    private async Task GrowAsync(IReadOnlyList<string> arguments)
    {
        var server = networkService.GetCurrentServer();
        var duration = serverOperationFormulas.CalculateGrowDuration(player, server);
        var result = await RunCancelableActionAsync(
            $"Growing {server.Hostname}",
            duration,
            cancellationToken => serverActions.GrowAsync(server.Hostname, threads: 1, cancellationToken));

        if (result is null)
            return;

        if (result.Succeeded)
        {
            terminal.WriteLine($"Grew server money by ${result.MoneyGrown:N2}.");
            terminal.WriteLine($"Experience gained: {result.ExperienceGained:N2}");
            terminal.WriteLine($"Security increased by {result.SecurityIncrease:F3}.");
            terminal.WriteLine($"Completed in {result.Duration.TotalSeconds:F1} game seconds.");
        }
        else
        {
            terminal.WriteLine(result.FailureMessage);
        }
    }

    private async Task WeakenAsync(IReadOnlyList<string> arguments)
    {
        var server = networkService.GetCurrentServer();
        var duration = serverOperationFormulas.CalculateWeakenDuration(player, server);
        var result = await RunCancelableActionAsync(
            $"Weakening {server.Hostname}",
            duration,
            cancellationToken => serverActions.WeakenAsync(server.Hostname, threads: 1, cancellationToken));

        if (result is null)
            return;

        if (result.Succeeded)
        {
            terminal.WriteLine($"Security decreased by {result.SecurityDecrease:F3}.");
            terminal.WriteLine($"Experience gained: {result.ExperienceGained:N2}");
            terminal.WriteLine($"Completed in {result.Duration.TotalSeconds:F1} game seconds.");
        }
        else
        {
            terminal.WriteLine(result.FailureMessage);
        }
    }

    private async Task<T?> RunCancelableActionAsync<T>(
        string title,
        TimeSpan duration,
        Func<CancellationToken, Task<T>> action)
        where T : class
    {
        using var cancellationSource = CancellationTokenSource.CreateLinkedTokenSource(terminal.StoppingToken);
        var startedAt = clock.Elapsed;

        var panel = new LivePanel(
            title,
            () => Math.Clamp((clock.Elapsed - startedAt).TotalSeconds / duration.TotalSeconds, 0.0, 1.0),
            () => "Busy...",
            [new Hotkey(ConsoleKey.C, cancellationSource.Cancel, "[Ctrl+C] cancel", ConsoleModifiers.Control)]);

        try
        {
            using (terminal.ShowLivePanel(panel))
                return await action(cancellationSource.Token);
        }
        catch (OperationCanceledException)
            when (cancellationSource.IsCancellationRequested && !terminal.StoppingToken.IsCancellationRequested)
        {
            terminal.WriteLine("Action canceled.");
            return null;
        }
    }
}

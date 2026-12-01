using NullByte.Core.Programs;
using NullByte.Core.Services;
using NullByte.ConsoleUI.Terminal.TabCompletion;

namespace NullByte.ConsoleUI.Commands.Groups;

/// <summary>Player-facing commands for acquiring and listing programs.</summary>
public sealed class DarkWebCommands(ProgramService programs, IGameOutput output) : ICommandGroup
{
    public void Register(CommandRegistry registry)
    {
        registry.Register(
            new CommandDefinition(
                "darkweb",
                "darkweb",
                "Browse programs available on the dark web.",
                BrowseAsync));

        registry.Register(
            new CommandDefinition(
                "darkweb buy",
                "darkweb buy <program>",
                "Purchase a program from the dark web.",
                BuyAsync)
            {
                MinArgs = 1,
                MaxArgs = 1,
                Completions = [new ArgumentCompletion { ArgumentIndex = 0, Values = ProgramCatalog.All.Select(program => program.Id).ToArray() }]
            });

        registry.Register(
            new CommandDefinition(
                "programs",
                "programs",
                "List the programs you own.",
                ListOwnedAsync));
    }

    private Task BrowseAsync(IReadOnlyList<string> arguments)
    {
        output.WriteLine("DARK WEB — PROGRAMS");
        foreach (var program in ProgramCatalog.All)
        {
            var status = programs.HasProgram(program.Id) ? "OWNED" : "$" + program.Price.ToString("N2");
            output.WriteLine("  " + program.Id.PadRight(16) + " " + program.Name + " — " + status);
            output.WriteLine("    " + program.Description);
        }
        output.WriteLine("Use 'darkweb buy <program>' to purchase software.");
        return Task.CompletedTask;
    }

    private Task BuyAsync(IReadOnlyList<string> arguments)
    {
        var result = programs.Purchase(arguments[0]);
        output.WriteLine(result.Succeeded
            ? "Purchased " + result.Program!.Name + " for $" + result.Cost.ToString("N2") + "."
            : result.FailureMessage);
        return Task.CompletedTask;
    }

    private Task ListOwnedAsync(IReadOnlyList<string> arguments)
    {
        var owned = programs.GetOwnedPrograms();
        output.WriteLine("OWNED PROGRAMS");
        if (owned.Count == 0)
        {
            output.WriteLine("You don't own any programs.");
            return Task.CompletedTask;
        }
        foreach (var program in owned)
            output.WriteLine("  " + program.Id.PadRight(16) + " " + program.Name);
        return Task.CompletedTask;
    }
}

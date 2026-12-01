using NullByte.Core.Domain;
using NullByte.Core.Programs;

namespace NullByte.Core.Services;

/// <summary>Queries player program ownership and applies purchase rules.</summary>
public sealed class ProgramService
{
    private readonly Player player;

    public ProgramService(Player player)
        => this.player = player ?? throw new ArgumentNullException(nameof(player));

    public bool HasProgram(string programId) => player.HasProgram(programId);

    public IReadOnlyList<ProgramDefinition> GetOwnedPrograms()
        => ProgramCatalog.All.Where(program => player.HasProgram(program.Id)).ToArray();

    public IReadOnlyList<ProgramDefinition> GetAvailablePrograms()
        => ProgramCatalog.All.Where(program => !player.HasProgram(program.Id)).ToArray();

    public ProgramPurchaseResult Purchase(string programId)
    {
        if (string.IsNullOrWhiteSpace(programId))
            return ProgramPurchaseResult.Failed("A program ID is required.");
        if (!ProgramCatalog.TryGet(programId, out var program) || program is null)
            return ProgramPurchaseResult.Failed("Unknown program: " + programId);
        if (player.HasProgram(program.Id))
            return ProgramPurchaseResult.Failed("You already own " + program.Name + ".");
        if (player.Money < program.Price || !player.TrySpendMoney(program.Price))
            return ProgramPurchaseResult.Failed("Not enough money. " + program.Name + " costs $" + program.Price.ToString("N2") + ".");

        if (!player.AddOwnedProgram(program.Id))
            throw new InvalidOperationException("The player unexpectedly acquired '" + program.Id + "' during purchase.");

        return new ProgramPurchaseResult(true, string.Empty, program.Price, program);
    }
}

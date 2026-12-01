namespace NullByte.Core.Programs;

/// <summary>Stable definitions of programs available in the game.</summary>
public static class ProgramCatalog
{
    public const string NetworkMapId = "network-map";

    private static readonly IReadOnlyList<ProgramDefinition> programs =
    [
        new(NetworkMapId, "Network Map Software", "Unlocks the discovered network topology map.", 500, ProgramCategory.FeatureUnlock)
    ];

    private static readonly IReadOnlyDictionary<string, ProgramDefinition> byId =
        programs.ToDictionary(program => program.Id, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<ProgramDefinition> All => programs;

    public static bool TryGet(string id, out ProgramDefinition? program)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return byId.TryGetValue(id, out program);
    }
}

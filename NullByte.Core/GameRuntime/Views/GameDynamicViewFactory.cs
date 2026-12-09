using System.Collections.Immutable;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;

namespace NullByte.Core.GameRuntime.Views;

/// <summary>
/// Projects only frequently changing values. This factory deliberately does not enumerate
/// the network, virtual file system or stable botnet state.
/// </summary>
internal static class GameDynamicViewFactory
{
    public static GameDynamicView Create(
        GameState state,
        IReadOnlyList<ITimedOperation> activeOperations,
        SkillFormulas skillFormulas)
    {
        var operations = activeOperations
            .Select(operation => new GameOperationView(
                operation.Id,
                operation.Type,
                operation.Target,
                operation.Owner,
                operation.Elapsed,
                operation.Duration))
            .OrderBy(operation => operation.Id, StringComparer.Ordinal)
            .ToImmutableArray();

        var skillExperience = Enum.GetValues<SkillKind>()
            .ToImmutableDictionary(
                kind => kind.ToString(),
                kind => state.Player.Skills.GetExperience(kind));

        var skillLevels = Enum.GetValues<SkillKind>()
            .ToImmutableDictionary(
                kind => kind.ToString(),
                kind => skillFormulas.CalculateLevel(kind, state.Player.Skills.GetExperience(kind)));

        return new GameDynamicView(
            state.Player.Money,
            state.Player.DiscoveredServerCount,
            skillExperience,
            skillLevels,
            operations,
            state.Botnet.TotalEarned);
    }
}
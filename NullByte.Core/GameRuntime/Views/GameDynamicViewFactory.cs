using System.Collections.Immutable;
using NullByte.Domain;
using NullByte.Domain.Activities;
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
        SkillFormulas skillFormulas,
        ActivityCatalog activityCatalog,
        ActivityFormulas? activityFormulas = null)
    {
        ArgumentNullException.ThrowIfNull(activityCatalog);
        activityFormulas ??= new ActivityFormulas(new BalanceConfig(), skillFormulas);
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
            state.Botnet.TotalEarned,
            (state.Activities.Current ?? state.Activities.LastActivity) is { } activity ? new ActivityProgressView(activity.Kind.ToString(), activity.DefinitionId, activity.Mode.ToString(), activity.Elapsed, activity.DurationSeconds > 0 ? Math.Clamp(activity.CycleSeconds / activity.DurationSeconds, 0, 1) : 0, activity.MoneyEarned, activity.ExperienceEarned, activity.Attempts, activity.Successes, activity.Repeat, activity.Lifecycle.ToString(), activity.Kind == ActivityKind.Crime ? activityFormulas.CrimeChance(activityCatalog.Crimes.Single(x => x.Id == activity.DefinitionId), state.Player.Skills) : null, activity.Kind == ActivityKind.Work ? state.Employment.GetReputation(activity.CompanyId ?? activity.DefinitionId) : null) : null,
            state.Player.CurrentServerId is { } currentServerId
                ? new TerminalLocationView(
                    state.Network.GetServer(currentServerId).Hostname,
                    state.Player.CurrentDirectory,
                    state.Network.GetServer(currentServerId).HasRootAccess)
                : null);
    }
}

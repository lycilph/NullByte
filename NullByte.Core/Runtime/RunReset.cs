using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Requirements;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal readonly record struct SimulationSettings(double Speed, bool IsPaused);

internal sealed record FreshRun(
    GameState State,
    ImmutableArray<FactionInvited> Invitations);

internal sealed record PrestigeResetResult(
    GameState State,
    ImmutableArray<string> Installed,
    int InstallCount,
    ImmutableArray<GameEvent> Events);

internal static class RunReset
{
    public static FreshRun CreateFresh(GameSetup setup, TimeProvider? timeProvider = null) =>
        CreateFresh(setup, new SimulationSettings(1d, false), timeProvider);

    public static FreshRun CreateFresh(
        GameSetup setup,
        SimulationSettings settings,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(setup);

        var state = CreateFreshState(setup, settings, timeProvider: timeProvider);
        var invitations = state.Factions.InviteEligible(RequirementRules.From(state))
            .Select(factionId => new FactionInvited(factionId))
            .ToImmutableArray();
        return new FreshRun(state, invitations);
    }

    public static PrestigeResetResult Prestige(
        GameState current,
        GameSetup setup,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(setup);

        var queued = current.Augmentations.Queued;
        if (queued.IsDefaultOrEmpty)
            throw new InvalidOperationException("Prestige requires at least one queued augmentation.");

        var activeOperations = current.Operations.Active
            .Select(operation => (operation.Id, operation.Type, TargetHostname: operation.GetTargetHostname(current.Network), operation.Owner))
            .ToArray();
        var homeServerId = current.Player.HomeServerId;
        var (homeFiles, homeDirectories) = current.Files.CaptureHost(homeServerId);
        var nextScriptPid = current.Scripts.NextPid;

        var installedLevels = current.Augmentations.Installed.ToDictionary(
            pair => pair.Key,
            pair => pair.Value,
            StringComparer.OrdinalIgnoreCase);
        var installed = ImmutableArray.CreateBuilder<string>(queued.Length);
        var installedEvents = ImmutableArray.CreateBuilder<GameEvent>(queued.Length);
        foreach (var augmentationId in queued)
        {
            var level = installedLevels.GetValueOrDefault(augmentationId) + 1;
            installedLevels[augmentationId] = level;
            installed.Add(augmentationId);
            installedEvents.Add(new AugmentationInstalled(augmentationId, level));
        }

        var installCount = checked(current.Augmentations.InstallCount + 1);
        var favor = FactionFormulas.ConvertReputationToFavor(
            current.Factions.FavorSnapshot,
            current.Factions.ReputationSnapshot,
            current.Balance);
        var permanent = new PermanentState(
            installedLevels.ToImmutableDictionary(
                pair => pair.Key,
                pair => pair.Value,
                StringComparer.OrdinalIgnoreCase),
            installCount,
            favor,
            current.Hardware.CapturePermanent(),
            current.Programs.CapturePermanent(),
            current.Chronicle.CapturePermanent(),
            homeFiles,
            homeDirectories);

        var nextState = CreateFreshState(
            setup,
            new SimulationSettings(current.Speed, current.IsPaused),
            current.Mode,
            bootstrap: false,
            timeProvider);
        nextState.Scripts.ContinuePidSequence(nextScriptPid);
        ApplyPermanent(nextState, permanent);
        BootstrapRun(nextState);
        var invitations = nextState.Factions.InviteEligible(RequirementRules.From(nextState));

        var events = ImmutableArray.CreateBuilder<GameEvent>(
            activeOperations.Length + installedEvents.Count + 1 + invitations.Length);
        foreach (var (id, type, targetHostname, owner) in activeOperations)
            events.Add(new OperationCanceled(id, OperationNames.Get(type), targetHostname, owner));
        events.AddRange(installedEvents);
        events.Add(new PrestigeCompleted(installCount, nextState.Scripts.NextPid));
        foreach (var factionId in invitations)
            events.Add(new FactionInvited(factionId));

        return new PrestigeResetResult(
            nextState,
            installed.ToImmutable(),
            installCount,
            events.MoveToImmutable());
    }

    private static GameState CreateFreshState(
        GameSetup setup,
        SimulationSettings settings,
        GameMode? mode = null,
        bool bootstrap = true,
        TimeProvider? timeProvider = null)
    {
        var state = new GameState(setup, mode ?? setup.Mode, timeProvider)
        {
            Speed = settings.Speed,
            IsPaused = settings.IsPaused
        };
        if (bootstrap)
            BootstrapRun(state);
        return state;
    }

    private static void BootstrapRun(GameState state)
    {
        if (state.Mode == GameMode.Freeplay)
        {
            foreach (var unlock in state.Content.Unlocks)
                state.Chronicle.Grant(Lifetime.Run, unlock.Id);
            return;
        }

        foreach (var unlock in state.Content.Unlocks)
        {
            if (unlock.InitiallyAvailable)
                state.Chronicle.Grant(Lifetime.Run, unlock.Id);
        }

        var initialization = state.Content.FindNarrativeEntry(GameContent.InitializationEntryId);
        if (initialization is not null)
            state.Chronicle.AddEntry(Lifetime.Run, initialization.Id, initialization.TextTemplate);
    }

    private static void ApplyPermanent(GameState state, PermanentState permanent)
    {
        state.Augmentations.ReplacePermanent(permanent.InstalledAugmentations, permanent.InstallCount);
        state.Factions.ReplaceFavor(permanent.FactionFavor);
        state.Hardware.ReplacePermanent(permanent.PermanentHardwareIds);
        state.Programs.ReplacePermanent(permanent.ProgramIds);
        state.Chronicle.ReplacePermanent(permanent.Chronicle);
        state.Files.ReplaceHost(state.Player.HomeServerId, permanent.HomeDirectories, permanent.HomeFiles);
    }
}

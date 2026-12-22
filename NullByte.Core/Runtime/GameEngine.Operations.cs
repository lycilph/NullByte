using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Skills;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private const int MaxThreads = 1024;

    private CommandResult<HackResult> Handle(HackCommand command, Actor actor)
    {
        if (command.Threads < 1 || command.Threads > MaxThreads)
            return CommandResult<HackResult>.Rejected("invalid-threads", $"Thread count must be between 1 and {MaxThreads}.");

        var target = state.Network.Get(state.Player.CurrentServer);
        if (target.MaximumMoney <= 0 || target.BaseDifficulty <= 0)
            return CommandResult<HackResult>.Rejected("server-not-hackable", $"Server '{target.Hostname}' cannot be hacked.");

        var level = state.GetHackingLevel();
        if (level < target.RequiredHackingLevel)
            return CommandResult<HackResult>.Rejected(
                "hacking-level-too-low",
                $"Hacking level {target.RequiredHackingLevel} is required to hack {target.Hostname}.");

        var modifiers = state.GetAugmentationModifiers();
        var duration = HackingFormulas.CalculateHackDuration(
            level,
            target,
            state.Balance,
            modifiers.Get(AugmentationModifier.HackingSpeed));
        var operation = state.Operations.Start(OperationType.Hack, target.Hostname, command.Threads, duration, actor);
        return CommandResult<HackResult>.Success(new HackResult(operation.Id, target.Hostname, duration));
    }

    private CommandResult<bool> Handle(CancelOperationCommand command, Actor actor)
    {
        var operation = state.Operations.FindOwned(command.OperationId, actor);
        if (operation is null)
            return CommandResult<bool>.Rejected(
                "operation-not-found-or-not-owned",
                "The operation is no longer active or is owned by another actor.");

        state.Operations.Remove(operation);
        Emit(new OperationCanceled(operation.Id, OperationNames.Get(operation.Type), operation.TargetHostname, operation.Owner));
        return CommandResult<bool>.Success(true);
    }

    private CommandResult<int> Handle(CancelOwnedOperationsCommand command, Actor actor)
    {
        var removed = state.Operations.RemoveOwned(actor);
        foreach (var operation in removed)
            Emit(new OperationCanceled(operation.Id, OperationNames.Get(operation.Type), operation.TargetHostname, operation.Owner));
        return CommandResult<int>.Success(removed.Count);
    }

    private CommandResult<double> Handle(SetSimulationSpeedCommand command, Actor actor)
    {
        if (!double.IsFinite(command.Speed) || command.Speed < 0.1 || command.Speed > 100)
            return CommandResult<double>.Rejected("invalid-speed", "Simulation speed must be between 0.1 and 100.");

        state.Speed = command.Speed;
        return CommandResult<double>.Success(state.Speed);
    }

    private CommandResult<bool> Handle(SetPausedCommand command, Actor actor)
    {
        state.IsPaused = command.Paused;
        return CommandResult<bool>.Success(state.IsPaused);
    }

    private void AdvanceOperations(TimeSpan fixedStep)
    {
        var operations = state.Operations.Active;
        for (var index = 0; index < operations.Count;)
        {
            var operation = operations[index];
            if (!operation.Advance(fixedStep))
            {
                index++;
                continue;
            }

            state.Operations.Remove(operation);
            ResolveOperation(operation);
        }
    }

    private void ResolveOperation(OperationState operation)
    {
        switch (operation.Type)
        {
            case OperationType.Hack:
                ResolveHack(operation);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation), operation.Type, "Unknown operation type.");
        }
    }

    private void ResolveHack(OperationState operation)
    {
        var target = state.Network.Get(operation.TargetHostname);
        var balance = state.Balance;
        var player = state.Player;
        var modifiers = state.GetAugmentationModifiers();
        var levelBefore = state.GetHackingLevel();
        var chance = HackingFormulas.CalculateHackChance(
            levelBefore,
            target.Security,
            target.RequiredHackingLevel,
            balance,
            modifiers.Get(AugmentationModifier.HackingChance));
        var roll = state.Random.NextDouble();
        var fullExperience = HackingFormulas.CalculateHackExperience(
            target.BaseDifficulty,
            operation.Threads,
            balance,
            modifiers.Get(AugmentationModifier.HackingExperience));

        var succeeded = roll < chance;
        decimal stolen = 0m;
        double experienceGained;
        if (succeeded)
        {
            var amount = HackingFormulas.CalculateHackAmount(
                levelBefore,
                target,
                operation.Threads,
                balance,
                modifiers.Get(AugmentationModifier.HackingMoney));
            stolen = target.RemoveMoney(amount);
            player.Money += stolen;
            target.IncreaseSecurity(HackingFormulas.CalculateHackSecurityIncrease(operation.Threads, balance));
            experienceGained = fullExperience;
        }
        else
        {
            experienceGained = fullExperience * balance.FailedHackExperienceFactor;
        }

        state.Player.AddExperience(SkillIds.Hacking, experienceGained);
        Emit(new HackCompleted(
            operation.Id,
            target.Hostname,
            succeeded,
            stolen,
            target.Security,
            experienceGained));

        var levelAfter = state.GetHackingLevel();
        if (levelAfter > levelBefore)
            Emit(new SkillLevelGained(SkillIds.Hacking, levelBefore, levelAfter));
    }
}

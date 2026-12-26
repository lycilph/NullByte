using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Operations;

internal static class OperationHandlers
{
    private const int MaxThreads = 1024;

    public static CommandResult<HackResult> Handle(HackCommand command, Actor actor, IGameCommandContext context)
    {
        if (command.Threads < 1 || command.Threads > MaxThreads)
            return CommandResult<HackResult>.Rejected("invalid-threads", $"Thread count must be between 1 and {MaxThreads}.");

        var target = context.Network.Get(context.Player.CurrentServerId);
        if (target.MaximumMoney <= 0 || target.BaseDifficulty <= 0)
            return CommandResult<HackResult>.Rejected("server-not-hackable", $"Server '{target.Hostname}' cannot be hacked.");
        if (!target.HasRootAccess)
        {
            return CommandResult<HackResult>.Rejected(
                "root-access-required",
                $"Root access is required to hack {target.Hostname}.");
        }

        var level = context.GetHackingLevel();
        if (level < target.RequiredHackingLevel)
        {
            return CommandResult<HackResult>.Rejected(
                "hacking-level-too-low",
                $"Hacking level {target.RequiredHackingLevel} is required to hack {target.Hostname}.");
        }

        var modifiers = context.GetAugmentationModifiers();
        var duration = HackingFormulas.CalculateHackDuration(
            level,
            target,
            context.Balance,
            modifiers.Get(AugmentationModifier.HackingSpeed));
        var operation = context.Operations.Start(OperationType.Hack, target.Id, command.Threads, duration, actor);
        return CommandResult<HackResult>.Success(new HackResult(operation.Id, target.Hostname, duration));
    }

    public static CommandResult<GrowResult> Handle(GrowCommand command, Actor actor, IGameCommandContext context)
    {
        if (command.Threads < 1 || command.Threads > MaxThreads)
            return CommandResult<GrowResult>.Rejected("invalid-threads", $"Thread count must be between 1 and {MaxThreads}.");

        var target = context.Network.Get(context.Player.CurrentServerId);
        if (!target.HasRootAccess)
        {
            return CommandResult<GrowResult>.Rejected(
                "root-access-required",
                $"Root access is required to grow {target.Hostname}.");
        }
        if (target.MaximumMoney <= 0 || target.BaseDifficulty <= 0 || target.GrowthParameter <= 0)
        {
            return CommandResult<GrowResult>.Rejected(
                "server-not-growable",
                $"Server '{target.Hostname}' cannot be grown.");
        }

        var modifiers = context.GetAugmentationModifiers();
        var duration = HackingFormulas.CalculateGrowDuration(
            context.GetHackingLevel(),
            target,
            context.Balance,
            modifiers.Get(AugmentationModifier.HackingSpeed));
        var operation = context.Operations.Start(OperationType.Grow, target.Id, command.Threads, duration, actor);
        return CommandResult<GrowResult>.Success(new GrowResult(operation.Id, target.Hostname, duration));
    }

    public static CommandResult<WeakenResult> Handle(WeakenCommand command, Actor actor, IGameCommandContext context)
    {
        if (command.Threads < 1 || command.Threads > MaxThreads)
            return CommandResult<WeakenResult>.Rejected("invalid-threads", $"Thread count must be between 1 and {MaxThreads}.");

        var target = context.Network.Get(context.Player.CurrentServerId);
        if (!target.HasRootAccess)
        {
            return CommandResult<WeakenResult>.Rejected(
                "root-access-required",
                $"Root access is required to weaken {target.Hostname}.");
        }
        if (target.MaximumMoney <= 0 || target.BaseDifficulty <= 0)
        {
            return CommandResult<WeakenResult>.Rejected(
                "server-not-hackable",
                $"Server '{target.Hostname}' cannot be weakened.");
        }

        var modifiers = context.GetAugmentationModifiers();
        var duration = HackingFormulas.CalculateWeakenDuration(
            context.GetHackingLevel(),
            target,
            context.Balance,
            modifiers.Get(AugmentationModifier.HackingSpeed));
        var operation = context.Operations.Start(OperationType.Weaken, target.Id, command.Threads, duration, actor);
        return CommandResult<WeakenResult>.Success(new WeakenResult(operation.Id, target.Hostname, duration));
    }

    public static CommandResult<BackdoorResult> Handle(BackdoorCommand command, Actor actor, IGameCommandContext context)
    {
        var target = context.Network.Get(context.Player.CurrentServerId);
        if (target.HasBackdoor)
        {
            return CommandResult<BackdoorResult>.Rejected(
                "backdoor-already-installed",
                $"{target.Hostname} already has a backdoor.");
        }
        if (!target.HasRootAccess)
        {
            return CommandResult<BackdoorResult>.Rejected(
                "root-access-required",
                $"Root access is required to install a backdoor on {target.Hostname}.");
        }
        if (target.MaximumMoney <= 0 || target.BaseDifficulty <= 0)
        {
            return CommandResult<BackdoorResult>.Rejected(
                "server-not-hackable",
                $"Server '{target.Hostname}' cannot be backdoored.");
        }

        var modifiers = context.GetAugmentationModifiers();
        var level = context.GetHackingLevel();
        if (level < target.RequiredHackingLevel)
        {
            return CommandResult<BackdoorResult>.Rejected(
                "hacking-level-too-low",
                $"Hacking level {target.RequiredHackingLevel} is required to backdoor {target.Hostname}.");
        }

        var duration = HackingFormulas.CalculateBackdoorDuration(
            level,
            target,
            context.Balance,
            modifiers.Get(AugmentationModifier.HackingSpeed));
        var operation = context.Operations.Start(OperationType.Backdoor, target.Id, 1, duration, actor);
        return CommandResult<BackdoorResult>.Success(new BackdoorResult(operation.Id, target.Hostname, duration));
    }

    public static CommandResult<bool> Handle(CancelOperationCommand command, Actor actor, IGameCommandContext context)
    {
        var operation = context.Operations.FindOwned(command.OperationId, actor);
        if (operation is null)
        {
            return CommandResult<bool>.Rejected(
                "operation-not-found-or-not-owned",
                "The operation is no longer active or is owned by another actor.");
        }

        context.Operations.Remove(operation);
        context.Emit(new OperationCanceled(
            operation.Id,
            OperationNames.Get(operation.Type),
            context.Network.Get(operation.TargetServerId).Hostname,
            operation.Owner));
        return CommandResult<bool>.Success(true);
    }

    public static CommandResult<int> Handle(CancelOwnedOperationsCommand command, Actor actor, IGameCommandContext context)
    {
        var removed = context.Operations.RemoveOwned(actor);
        foreach (var operation in removed)
        {
            context.Emit(new OperationCanceled(
                operation.Id,
                OperationNames.Get(operation.Type),
                context.Network.Get(operation.TargetServerId).Hostname,
                operation.Owner));
        }
        return CommandResult<int>.Success(removed.Count);
    }

    public static CommandResult<double> Handle(SetSimulationSpeedCommand command, Actor actor, IGameCommandContext context)
    {
        if (!double.IsFinite(command.Speed) || command.Speed < 0.1 || command.Speed > 100)
            return CommandResult<double>.Rejected("invalid-speed", "Simulation speed must be between 0.1 and 100.");

        context.SetSpeed(command.Speed);
        return CommandResult<double>.Success(command.Speed);
    }

    public static CommandResult<bool> Handle(SetPausedCommand command, Actor actor, IGameCommandContext context)
    {
        context.SetPaused(command.Paused);
        return CommandResult<bool>.Success(command.Paused);
    }

    public static void Advance(IGameUpdateContext context)
    {
        var operations = context.Operations.Active;
        for (var index = 0; index < operations.Count;)
        {
            var operation = operations[index];
            if (!operation.Advance(context.FixedStep))
            {
                index++;
                continue;
            }

            context.Operations.Remove(operation);
            ResolveOperation(context, operation);
        }
    }

    private static void ResolveOperation(IGameMutableContext context, OperationState operation)
    {
        switch (operation.Type)
        {
            case OperationType.Hack:
                ResolveHack(context, operation);
                break;
            case OperationType.Grow:
                ResolveGrow(context, operation);
                break;
            case OperationType.Weaken:
                ResolveWeaken(context, operation);
                break;
            case OperationType.Backdoor:
                ResolveBackdoor(context, operation);
                break;
            case OperationType.Analyze:
                ResolveAnalyze(context, operation);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation), operation.Type, "Unknown operation type.");
        }
    }

    private static void ResolveHack(IGameMutableContext context, OperationState operation)
    {
        var target = context.Network.Get(operation.TargetServerId);
        var balance = context.Balance;
        var player = context.Player;
        var modifiers = context.GetAugmentationModifiers();
        var levelBefore = context.GetHackingLevel();
        var chance = HackingFormulas.CalculateHackChance(
            levelBefore,
            target.Security,
            target.RequiredHackingLevel,
            balance,
            modifiers.Get(AugmentationModifier.HackingChance));
        var roll = context.Random.NextDouble();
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

        context.Player.AddExperience(SkillIds.Hacking, experienceGained);
        context.Emit(new HackCompleted(
            operation.Id,
            target.Hostname,
            succeeded,
            stolen,
            target.Security,
            experienceGained));
        EmitSkillLevelGain(context, levelBefore);
        EmitNewFactionInvitations(context);
    }

    private static void ResolveGrow(IGameMutableContext context, OperationState operation)
    {
        var target = context.Network.Get(operation.TargetServerId);
        var balance = context.Balance;
        var modifiers = context.GetAugmentationModifiers();
        var levelBefore = context.GetHackingLevel();
        var moneyGrown = target.AddMoney(HackingFormulas.CalculateGrowAmount(
            target,
            operation.Threads,
            balance,
            modifiers.Get(AugmentationModifier.HackingGrow)));
        target.IncreaseSecurity(HackingFormulas.CalculateGrowSecurityIncrease(operation.Threads, balance));
        var experience = HackingFormulas.CalculateHackExperience(
            target.BaseDifficulty,
            operation.Threads,
            balance,
            modifiers.Get(AugmentationModifier.HackingExperience));
        context.Player.AddExperience(SkillIds.Hacking, experience);
        context.Emit(new GrowCompleted(
            operation.Id,
            target.Hostname,
            moneyGrown,
            target.Security,
            experience));
        EmitSkillLevelGain(context, levelBefore);
        EmitNewFactionInvitations(context);
    }

    private static void ResolveWeaken(IGameMutableContext context, OperationState operation)
    {
        var target = context.Network.Get(operation.TargetServerId);
        var balance = context.Balance;
        var modifiers = context.GetAugmentationModifiers();
        var levelBefore = context.GetHackingLevel();
        var securityReduced = target.DecreaseSecurity(
            HackingFormulas.CalculateWeakenSecurityDecrease(operation.Threads, balance));
        var experience = HackingFormulas.CalculateHackExperience(
            target.BaseDifficulty,
            operation.Threads,
            balance,
            modifiers.Get(AugmentationModifier.HackingExperience));
        context.Player.AddExperience(SkillIds.Hacking, experience);
        context.Emit(new WeakenCompleted(
            operation.Id,
            target.Hostname,
            securityReduced,
            target.Security,
            experience));
        EmitSkillLevelGain(context, levelBefore);
        EmitNewFactionInvitations(context);
    }

    private static void ResolveBackdoor(IGameMutableContext context, OperationState operation)
    {
        var target = context.Network.Get(operation.TargetServerId);
        target.InstallBackdoor();
        context.Emit(new BackdoorCompleted(operation.Id, target.Hostname));
        EmitNewFactionInvitations(context);
    }

    private static void EmitNewFactionInvitations(IGameMutableContext context)
    {
        foreach (var factionId in context.Factions.InviteEligible(Requirements.RequirementRules.From(context)))
            context.Emit(new Factions.FactionInvited(factionId));
    }

    private static void ResolveAnalyze(IGameMutableContext context, OperationState operation)
    {
        var target = context.Network.Get(operation.TargetServerId);
        var ports = target.SupportedPorts
            .OrderBy(port => port)
            .Select(port => new AnalyzePortStatus(port, target.HasPortOpen(port)))
            .ToImmutableArray();
        context.Emit(new AnalyzeCompleted(
            operation.Id,
            new AnalyzeResult(
                target.Hostname,
                target.HasRootAccess,
                target.HasBackdoor,
                target.RequiredPorts,
                ports,
                target.Money,
                target.MaximumMoney,
                target.Security,
                target.MinimumSecurity,
                target.RequiredHackingLevel,
                target.GrowthParameter,
                target.BaseDifficulty,
                target.RamGb)));
    }

    private static void EmitSkillLevelGain(IGameMutableContext context, int previousLevel)
    {
        var newLevel = context.GetHackingLevel();
        if (newLevel > previousLevel)
            context.Emit(new SkillLevelGained(SkillIds.Hacking, previousLevel, newLevel));
    }
}

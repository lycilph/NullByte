using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Player;

internal static class PlayerHandlers
{
    public static CommandResult<SetHackingLevelResult> Handle(
        SetHackingLevelCommand command,
        Actor _,
        IGameCommandContext context)
    {
        if (command.Level < 1)
            return CommandResult<SetHackingLevelResult>.Rejected("invalid-hacking-level", "Hacking level must be at least 1.");

        var modifiers = context.GetAugmentationModifiers();
        double threshold;
        try
        {
            threshold = SkillFormulas.CalculateExperienceForLevel(SkillIds.Hacking, command.Level, context.Balance, modifiers);
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or InvalidOperationException)
        {
            return CommandResult<SetHackingLevelResult>.Rejected("hacking-level-too-high", "That hacking level is too high.");
        }

        var experience = threshold + 1d;
        if (!double.IsFinite(experience))
            return CommandResult<SetHackingLevelResult>.Rejected("hacking-level-too-high", "That hacking level is too high.");

        var levelBefore = context.GetHackingLevel();
        context.Player.SetExperience(SkillIds.Hacking, experience);
        var levelAfter = context.GetHackingLevel();
        if (levelAfter > levelBefore)
            context.Emit(new SkillLevelGained(SkillIds.Hacking, levelBefore, levelAfter));

        return CommandResult<SetHackingLevelResult>.Success(
            new SetHackingLevelResult(levelAfter, experience));
    }

    public static CommandResult<decimal> Handle(
        EarnMoneyCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (command.Amount <= 0m)
            return CommandResult<decimal>.Rejected("invalid-amount", "The earned amount must be positive.");
        if (command.Amount > decimal.MaxValue - context.Player.Money)
        {
            return CommandResult<decimal>.Rejected(
                "money-overflow",
                "The amount would exceed the maximum supported balance.");
        }

        context.Player.Money += command.Amount;
        context.Emit(new MoneyEarned(command.Amount, context.Player.Money, command.Reason, actor));
        return CommandResult<decimal>.Success(context.Player.Money);
    }

    public static CommandResult<bool> Handle(
        RecordStatusInspectedCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        _ = command;
        _ = actor;
        context.Emit(new StatusInspected());
        return CommandResult<bool>.Success(true);
    }

    public static PlayerProfileQueryResult Handle(GetPlayerProfileQuery _, IGameQueryContext context) =>
        new(
            context.Player.Money,
            context.Network.Get(context.Player.HomeServerId).Hostname,
            context.Network.Get(context.Player.CurrentServerId).Hostname,
            context.Player.CurrentDirectory,
            context.GetHackingLevel(),
            context.Player.HackingExperience,
            context.Player.DiscoveredServers
                .Select(serverId => context.Network.Get(serverId).Hostname)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToImmutableArray(),
            SkillViews.CreateQueryResults(context.Content, context.Balance, context.Player, context.GetAugmentationModifiers()));

    public static decimal Handle(GetMoneyQuery query, IGameQueryContext context) => context.Player.Money;
}

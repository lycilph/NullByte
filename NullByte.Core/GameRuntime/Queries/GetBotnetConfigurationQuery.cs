using NullByte.Domain.Gameplay;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetBotnetConfigurationQuery : IGameQuery<BotnetConfigurationView>;

internal sealed class GetBotnetConfigurationQueryHandler(BalanceConfig balance)
    : IGameQueryHandler<GetBotnetConfigurationQuery, BotnetConfigurationView>
{
    public BotnetConfigurationView Handle(GetBotnetConfigurationQuery query, NullByte.Domain.GameState state) =>
        new(
            balance.BotnetMaxLevel,
            balance.BotnetMaxRam,
            balance.BotnetMaxCores,
            "Upgrade level",
            "Upgrade RAM",
            "Upgrade cores",
            "Increases the node's production level.",
            "Doubles the node's RAM and increases production.",
            "Adds a core and increases production.");
}

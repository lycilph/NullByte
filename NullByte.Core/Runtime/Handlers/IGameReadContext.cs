using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;

namespace NullByte.Core.Runtime;

internal interface IGameReadContext
{
    GameSetup Setup { get; }

    GameClock Clock { get; }

    ProgressionMode Mode { get; }

    GameContent Content => Setup.Content;

    BalanceConfig Balance => Setup.Balance;
}

using NullByte.Core.Contracts;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Player;

public sealed record GetPlayerProfileQuery : IQuery<PlayerProfileView>;

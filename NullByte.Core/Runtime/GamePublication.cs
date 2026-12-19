using System.Collections.Immutable;
using NullByte.Core.Views;

namespace NullByte.Core.Runtime;

internal sealed record GamePublication(GameView View, ImmutableArray<GameEvent> Events);

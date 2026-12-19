using NullByte.Core.Contracts;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal sealed record GamePublication(GameView View, ImmutableArray<GameEvent> Events);

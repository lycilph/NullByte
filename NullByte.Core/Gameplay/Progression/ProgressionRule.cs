using NullByte.Core.Contracts;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Progression;

internal sealed record ProgressionRule(
    string Id,
    ProgressionScope Scope,
    Func<GameEvent, bool> Matches,
    Func<GameState, bool>? CanApply,
    ImmutableArray<RuleEffect> Effects,
    bool Repeatable = false);

using NullByte.Core.Contracts;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.EventRules;

internal sealed record EventRule(
    string Id,
    Lifetime Lifetime,
    Func<GameEvent, bool> Matches,
    Func<IGameCommandContext, bool>? CanApply,
    ImmutableArray<RuleEffect> Effects,
    bool Repeatable = false);

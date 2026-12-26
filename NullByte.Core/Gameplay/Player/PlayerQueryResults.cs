using NullByte.Core.Gameplay.Skills;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Player;

public sealed record PlayerProfileQueryResult(
    decimal Money,
    string HomeServer,
    string CurrentServer,
    string CurrentDirectory,
    int HackingLevel,
    double HackingExperience,
    ImmutableArray<string> DiscoveredServers,
    ImmutableArray<SkillQueryResult> Skills = default);

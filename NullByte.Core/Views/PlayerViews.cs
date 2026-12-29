using System.Diagnostics;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

[DebuggerDisplay("{CurrentServer}, money = {Money}, hacking = {HackingLevel}")]
public sealed record PlayerView(
    decimal Money,
    string CurrentServer,
    string HomeServer,
    string CurrentDirectory,
    int HackingLevel,
    double HackingExperience,
    double HackingLevelStartExperience = 0d,
    double HackingExperienceForNextLevel = 0d,
    int DiscoveredServerCount = 0,
    ImmutableArray<SkillView> Skills = default,
    bool HasRootAccess = false)
{
    public bool Equals(PlayerView? other) =>
        other is not null &&
        Money == other.Money &&
        CurrentServer == other.CurrentServer &&
        HomeServer == other.HomeServer &&
        CurrentDirectory == other.CurrentDirectory &&
        HasRootAccess == other.HasRootAccess &&
        HackingLevel == other.HackingLevel &&
        HackingExperience.Equals(other.HackingExperience) &&
        HackingLevelStartExperience.Equals(other.HackingLevelStartExperience) &&
        HackingExperienceForNextLevel.Equals(other.HackingExperienceForNextLevel) &&
        DiscoveredServerCount == other.DiscoveredServerCount &&
        Skills.SequenceEqual(other.Skills);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Money);
        hash.Add(CurrentServer);
        hash.Add(HomeServer);
        hash.Add(CurrentDirectory);
        hash.Add(HasRootAccess);
        hash.Add(HackingLevel);
        hash.Add(HackingExperience);
        hash.Add(HackingLevelStartExperience);
        hash.Add(HackingExperienceForNextLevel);
        hash.Add(DiscoveredServerCount);
        return hash.ToHashCode();
    }
}

public sealed record SkillView(
    string Id,
    int Level,
    double Experience,
    double LevelStartExperience,
    double ExperienceForNextLevel);

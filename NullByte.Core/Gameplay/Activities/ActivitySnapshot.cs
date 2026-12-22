using NullByte.Core.Gameplay.Factions;

namespace NullByte.Core.Gameplay.Activities;

public sealed record SnapshotActivity(
    ActivityKind Kind,
    string CourseId,
    string FacilityId,
    ActivityMode Mode,
    TimeSpan Elapsed,
    decimal MoneySpent,
    double HackingExperienceGained,
    string FactionId = "",
    FactionWorkKind WorkKind = FactionWorkKind.Hacking,
    double FactionReputationGained = 0d);

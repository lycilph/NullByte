namespace NullByte.Core.Gameplay.Skills;

public sealed record SkillQueryResult(
    string Id,
    int Level,
    double Experience,
    double LevelStartExperience,
    double ExperienceForNextLevel);

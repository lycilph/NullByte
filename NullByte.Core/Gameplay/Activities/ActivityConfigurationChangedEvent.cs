namespace NullByte.Core.Gameplay.Activities;

/// <summary>
/// Published when something that <c>GetActivityConfigurationQuery</c> or <c>GetSkillProgressQuery</c> reports
/// has changed: a skill level, employment, or the rank the player can work at.
/// Continuously changing values (experience, money, reputation) are part of <c>GameDynamicView</c> instead.
/// </summary>
public sealed record ActivityConfigurationChangedEvent(long Sequence) : GameEvent(Sequence);

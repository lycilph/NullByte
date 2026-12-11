namespace NullByte.ScriptApi;

/// <summary>Player information exposed through <c>nb.Player</c>.</summary>
public interface IScriptPlayerApi
{
    /// <summary>The player's current money.</summary>
    decimal Money { get; }

    /// <summary>Gets every skill's level and experience.</summary>
    [RamCost(0.1)]
    Task<ScriptSkillsInfo> GetSkillsAsync();

    /// <summary>Gets one skill's level by name (<c>hacking</c>, <c>strength</c>, <c>defense</c>, <c>dexterity</c>, <c>agility</c>, <c>charisma</c>).</summary>
    [RamCost(0.1)]
    Task<int> GetSkillLevelAsync(string skill);
}

/// <summary>One skill's level and accumulated experience.</summary>
public sealed record ScriptSkillInfo(int Level, double Experience);

/// <summary>All six player skills.</summary>
public sealed record ScriptSkillsInfo(
    ScriptSkillInfo Hacking,
    ScriptSkillInfo Strength,
    ScriptSkillInfo Defense,
    ScriptSkillInfo Dexterity,
    ScriptSkillInfo Agility,
    ScriptSkillInfo Charisma);

using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Skills;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptPlayerApiAdapter(ScriptApiAdapter core) : IScriptPlayerApi
{
    public decimal Money
    {
        get
        {
            core.CancellationToken.ThrowIfCancellationRequested();
            core.RequireCapability(UnlockIds.PlayerProfile);
            return core.Game.Current.Player.Money;
        }
    }

    public async Task<ScriptSkillsInfo> GetSkillsAsync()
    {
        core.CancellationToken.ThrowIfCancellationRequested();
        core.RequireCapability(UnlockIds.PlayerProfile);
        var profile = await core.Game
            .QueryAsync(new GetPlayerProfileQuery(), core.CancellationToken)
            .ConfigureAwait(false);
        core.CancellationToken.ThrowIfCancellationRequested();

        ScriptSkillInfo Skill(string id)
        {
            var skill = profile.Skills.FirstOrDefault(item =>
                string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
            return skill is null
                ? new ScriptSkillInfo(1, 0d)
                : new ScriptSkillInfo(skill.Level, skill.Experience);
        }

        return new ScriptSkillsInfo(
            Skill(SkillIds.Hacking),
            Skill(SkillIds.Strength),
            Skill(SkillIds.Defense),
            Skill(SkillIds.Dexterity),
            Skill(SkillIds.Agility),
            Skill(SkillIds.Charisma));
    }
}

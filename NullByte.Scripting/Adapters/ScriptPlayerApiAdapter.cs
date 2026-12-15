using NullByte.Core.GameRuntime.Queries;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptPlayerApiAdapter(ScriptApiAdapter core) : IScriptPlayerApi
{
    public decimal Money
    {
        get
        {
            core.CancellationToken.ThrowIfCancellationRequested();
            core.RequireCapability("player.profile");
            return core.Game.Current.PlayerMoney;
        }
    }

    public async Task<ScriptSkillsInfo> GetSkillsAsync()
    {
        var progress = await core.QueryAsync(new GetSkillProgressQuery()).ConfigureAwait(false);
        var experience = core.Game.Current.SkillExperience;

        ScriptSkillInfo Skill(string name)
        {
            var view = progress.Skills.FirstOrDefault(item => string.Equals(item.Skill, name, StringComparison.OrdinalIgnoreCase));
            var level = view?.Level ?? core.Game.Current.SkillLevels.GetValueOrDefault(name, 1);
            return new ScriptSkillInfo(level, experience.GetValueOrDefault(name));
        }

        return new ScriptSkillsInfo(
            Skill("Hacking"), Skill("Strength"), Skill("Defense"),
            Skill("Dexterity"), Skill("Agility"), Skill("Charisma"));
    }
}

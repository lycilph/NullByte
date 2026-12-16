using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class ActivityConfigurationWatcherTests
{
    [Fact]
    public void Observe_FirstCall_OnlyEstablishesTheBaseline()
    {
        var (watcher, state) = Create();

        Assert.False(watcher.Observe(state));
        Assert.False(watcher.Observe(state));
    }

    [Fact]
    public void Observe_SkillLevelIncrease_ReportsOneChange()
    {
        var (watcher, state) = Create();
        watcher.Observe(state);

        state.Player.Skills.AddExperience(SkillKind.Hacking, 1_000_000);

        Assert.True(watcher.Observe(state));
        Assert.False(watcher.Observe(state));
    }

    [Fact]
    public void Observe_ExperienceWithoutLevelChange_ReportsNothing()
    {
        var (watcher, state) = Create();
        watcher.Observe(state);

        state.Player.Skills.AddExperience(SkillKind.Hacking, 0.001);

        Assert.False(watcher.Observe(state));
    }

    [Fact]
    public void Observe_StartingAJob_ReportsOneChange()
    {
        var (watcher, state) = Create();
        watcher.Observe(state);

        state.Employment.SetJob("pixelworks", "software", 0);

        Assert.True(watcher.Observe(state));
        Assert.False(watcher.Observe(state));
    }

    [Fact]
    public void Observe_ReputationGainWithoutNewRank_ReportsNothing()
    {
        var (watcher, state) = Create();
        state.Employment.SetJob("pixelworks", "software", 0);
        watcher.Observe(state);

        state.Employment.AddReputation("pixelworks", 0.1);

        Assert.False(watcher.Observe(state));
    }

    private static (ActivityConfigurationWatcher Watcher, NullByte.Domain.GameState State) Create()
    {
        var catalog = GameFactory.MapActivityCatalog(TestActivityCatalogProvider.Instance.Load());
        var skills = new SkillFormulas(new BalanceConfig());
        return (new ActivityConfigurationWatcher(catalog, skills), GameRuntimeTestFactory.CreateState());
    }
}

using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;
using System.Text.Json;

namespace NullByte.Core.Tests;

public sealed class CrimeActivityTests
{
    private static ImmutableDictionary<string, double> Rates(params (string SkillId, double Rate)[] rates) =>
        rates.ToImmutableDictionary(pair => pair.SkillId, pair => pair.Rate, StringComparer.Ordinal);

    private static GameContent ContentWithCrime(
        TimeSpan duration,
        double difficulty = 0.000001d,
        decimal money = 100m) =>
        new()
        {
            Crimes =
            [
                new CrimeDefinition(
                    "test-crime",
                    "Test Crime",
                    "A test crime.",
                    duration,
                    money,
                    difficulty,
                    Rates((SkillIds.Hacking, 10d), (SkillIds.Charisma, 5d)),
                    Rates((SkillIds.Hacking, 1d), (SkillIds.Charisma, 1d)))
            ]
        };

    [Fact]
    public void GetActivityCatalogQuery_IncludesAuthoredCrimeSuccessWeights()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Content", "activities.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var authored = new Dictionary<string, ImmutableDictionary<string, double>>(StringComparer.Ordinal);
        var crimes = new List<CrimeDefinition>();
        foreach (var element in document.RootElement.GetProperty("crimes").EnumerateArray())
        {
            var id = element.GetProperty("id").GetString()!;
            var name = element.GetProperty("name").GetString()!;
            var duration = TimeSpan.FromSeconds(element.GetProperty("durationSeconds").GetDouble());
            var money = element.GetProperty("money").GetDecimal();
            var difficulty = element.GetProperty("difficulty").GetDouble();
            var experience = ReadRates(element.GetProperty("experience"));
            var weights = ReadRates(element.GetProperty("successWeights"));
            authored[id] = weights;
            crimes.Add(new CrimeDefinition(
                id,
                name,
                name,
                duration,
                money,
                difficulty,
                experience,
                weights));
        }

        var engine = TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent { Crimes = [.. crimes] }
        });
        var catalog = engine.ExecuteQuery(new GetActivityCatalogQuery());

        Assert.Equal(crimes.Count, catalog.Crimes.Length);
        foreach (var crime in catalog.Crimes)
        {
            var expected = authored[crime.Id];
            Assert.Equal(expected.Count, crime.SuccessWeights.Count);
            foreach (var (skillId, weight) in expected)
                Assert.Equal(weight, crime.SuccessWeights[skillId]);
        }
    }

    private static ImmutableDictionary<string, double> ReadRates(JsonElement element)
    {
        var builder = ImmutableDictionary.CreateBuilder<string, double>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
            builder[property.Name] = property.Value.GetDouble();
        return builder.ToImmutable();
    }

    [Fact]
    public void StartCrimeCommand_RepeatFalse_StopsWithCompletedAfterSingleAttempt()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = ContentWithCrime(TimeSpan.FromMilliseconds(100))
        });
        var started = TestGame.ExecuteSuccess(
            engine,
            new StartCrimeCommand("test-crime", ActivityMode.Background, Repeat: false),
            Actor.Script("s1"));
        var startedPublication = engine.Commit();

        Assert.Equal(new CrimeStartResult("test-crime", ActivityMode.Background), started);
        var view = startedPublication.View.Activity!;
        Assert.Equal(new ActivityTarget.Crime("test-crime"), view.Target);
        Assert.Equal(0, view.Attempts);
        Assert.Equal(0, view.Successes);

        TestGame.RunSteps(engine, 1);
        var halfway = engine.Commit();
        Assert.Empty(halfway.Events);
        Assert.Equal(TimeSpan.FromMilliseconds(50), halfway.View.Activity!.Elapsed);
        Assert.Equal(0, halfway.View.Activity.Attempts);
        Assert.Equal(0, halfway.View.Activity.Successes);

        TestGame.RunSteps(engine, 1);
        var completed = engine.Commit();
        Assert.Equal(2, completed.Events.Length);
        var crimeCompleted = Assert.IsType<CrimeCompleted>(completed.Events[0]);
        Assert.Equal("test-crime", crimeCompleted.CrimeId);
        Assert.True(crimeCompleted.Succeeded);
        Assert.Equal(80m, crimeCompleted.MoneyAwarded);
        var stopped = Assert.IsType<ActivityStopped>(completed.Events[1]);
        Assert.Equal(new ActivityTarget.Crime("test-crime"), stopped.Target);
        Assert.Equal(ActivityStopReason.Completed, stopped.Reason);
        Assert.Null(completed.View.Activity);
        Assert.Equal(80m, completed.View.Player.Money);

        TestGame.RunSteps(engine, 3);
        var afterStop = engine.Commit();
        Assert.Empty(afterStop.Events);
        Assert.Equal(80m, afterStop.View.Player.Money);
        Assert.Null(afterStop.View.Activity);
    }

    [Fact]
    public void Crime_RepeatTrue_UpdatesAttemptAndSuccessCountersWhileActive()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = ContentWithCrime(TimeSpan.FromMilliseconds(50))
        });
        TestGame.ExecuteSuccess(
            engine,
            new StartCrimeCommand("test-crime", ActivityMode.Background),
            Actor.Script("s1"));
        engine.Commit();

        TestGame.RunSteps(engine, 1);
        var first = engine.Commit();
        Assert.Single(first.Events.OfType<CrimeCompleted>());
        var firstActivity = first.View.Activity!;
        Assert.Equal(1, firstActivity.Attempts);
        Assert.Equal(1, firstActivity.Successes);
        Assert.Equal(80m, first.View.Player.Money);

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var savedActivity = Assert.IsType<SnapshotActivity>(snapshot.Activity);
        Assert.True(savedActivity.Repeat);
        Assert.Equal(1, savedActivity.Attempts);
        Assert.Equal(1, savedActivity.Successes);

        TestGame.RunSteps(engine, 1);
        var second = engine.Commit();
        Assert.Single(second.Events.OfType<CrimeCompleted>());
        var secondActivity = second.View.Activity!;
        Assert.Equal(2, secondActivity.Attempts);
        Assert.Equal(2, secondActivity.Successes);
        Assert.Equal(160m, second.View.Player.Money);
    }

    [Fact]
    public void Crime_RepeatTrueWithFailedAttempt_IncrementsAttemptsButNotSuccesses()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = ContentWithCrime(TimeSpan.FromMilliseconds(50), difficulty: 1e300d)
        });
        TestGame.ExecuteSuccess(
            engine,
            new StartCrimeCommand("test-crime", ActivityMode.Background),
            Actor.Script("s1"));
        engine.Commit();

        TestGame.RunSteps(engine, 2);
        var publication = engine.Commit();

        Assert.Equal(2, publication.Events.OfType<CrimeCompleted>().Count());
        var activity = publication.View.Activity!;
        Assert.Equal(2, activity.Attempts);
        Assert.Equal(0, activity.Successes);
        Assert.Equal(0m, publication.View.Player.Money);
    }

    [Fact]
    public void GameSnapshot_PreservesRepeatFlagAndRestoresSingleAttemptCrimeBehavior()
    {
        var content = ContentWithCrime(TimeSpan.FromMilliseconds(150));
        var setup = TestSetup.Starter with { Content = content };
        var original = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(
            original,
            new StartCrimeCommand("test-crime", ActivityMode.Background, Repeat: false),
            Actor.Script("s1"));
        original.Commit();
        TestGame.RunSteps(original, 1);
        original.Commit();

        var snapshot = original.ExecuteQuery(new GetSaveSnapshotQuery());
        var savedActivity = Assert.IsType<SnapshotActivity>(snapshot.Activity);
        Assert.False(savedActivity.Repeat);
        Assert.Equal(0, savedActivity.Attempts);
        Assert.Equal(0, savedActivity.Successes);
        var restored = TestGame.CreateRestoredEngine(snapshot, setup);

        Assert.Equal(original.Current.Activity, restored.Current.Activity);

        TestGame.RunSteps(original, 2);
        TestGame.RunSteps(restored, 2);
        var originalPublication = original.Commit();
        var restoredPublication = restored.Commit();

        Assert.Null(originalPublication.View.Activity);
        Assert.Null(restoredPublication.View.Activity);
        Assert.Single(originalPublication.Events.OfType<CrimeCompleted>());
        Assert.Single(restoredPublication.Events.OfType<CrimeCompleted>());
        var stopped = Assert.Single(restoredPublication.Events.OfType<ActivityStopped>());
        Assert.Equal(ActivityStopReason.Completed, stopped.Reason);
        Assert.Equal(originalPublication.View.Player, restoredPublication.View.Player);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(1, 2)]
    public void GameSnapshot_InvalidActivityAttemptCounters_IsRejected(int attempts, int successes)
    {
        var engine = TestGame.CreateEngine();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var valid = new SnapshotActivity(
            new ActivityTarget.Crime(GameContent.MugCrimeId),
            ActivityMode.Background,
            TimeSpan.FromSeconds(1),
            0m,
            ExperienceGained: ImmutableDictionary<string, double>.Empty,
            Repeat: false,
            Attempts: attempts,
            Successes: successes);

        Assert.Throws<ArgumentException>(() =>
            TestGame.CreateRestoredEngine(snapshot with { Activity = valid }));
    }
}

using NullByte.Core.Conditions;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.Gameplay.Progression;
using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Progression;
using System.Text.Json;

namespace NullByte.Core.GameRuntime.Simulation;

/// <summary>Completes authored Tutorial milestones from validated gameplay facts.</summary>
public sealed class ProgressionFactsProcessor : IFactsProcessor
{
    private readonly GameplayProgressionCatalog catalog;

    public ProgressionFactsProcessor(GameplayProgressionCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        this.catalog = catalog;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(context);

        if (state.Progression.Mode != ProgressionMode.Tutorial || facts.Count == 0)
            return;

        HashSet<string> completedOrStaged = new(state.Progression.CompletedMilestoneIds, StringComparer.Ordinal);
        List<string> milestonesToComplete = [];

        foreach (var fact in facts)
        {
            var candidates = catalog.Milestones
                .Where(milestone =>
                    milestone.FactId.Equals(fact.Id, StringComparison.Ordinal) &&
                    !completedOrStaged.Contains(milestone.Id))
                .ToArray();
            if (candidates.Length == 0)
                continue;

            var payload = JsonSerializer.SerializeToElement(fact, fact.GetType(), JsonOptions);
            foreach (var milestone in candidates)
            {
                if (!MatchesFilters(payload, milestone.Filters))
                    continue;

                completedOrStaged.Add(milestone.Id);
                milestonesToComplete.Add(milestone.Id);
            }
        }

        // All fact payloads and filters are evaluated before state changes. This keeps malformed
        // authored data from leaving a partially-applied progression pass.
        foreach (var milestoneId in milestonesToComplete)
        {
            if (state.Progression.CompleteMilestone(milestoneId))
                context.PublishEvent(sequence => new MilestoneCompletedEvent(sequence, milestoneId));
        }
    }

    private static bool MatchesFilters(JsonElement payload, IReadOnlyList<FactPayloadFilter> filters) =>
        filters.All(filter => MatchesFilter(payload, filter));

    private static bool MatchesFilter(JsonElement payload, FactPayloadFilter filter)
    {
        if (!payload.TryGetProperty(filter.Field, out var actual))
            return false;

        return filter.Operator switch
        {
            FactPayloadFilterOperator.Equals => AreEqual(actual, filter.Value),
            FactPayloadFilterOperator.NotEquals => !AreEqual(actual, filter.Value),
            FactPayloadFilterOperator.GreaterThan => CompareNumbers(actual, filter.Value) is > 0,
            FactPayloadFilterOperator.LessThan => CompareNumbers(actual, filter.Value) is < 0,
            FactPayloadFilterOperator.Contains => ContainsString(actual, filter.Value),
            _ => false
        };
    }

    private static bool AreEqual(JsonElement actual, JsonElement expected)
    {
        if (actual.ValueKind != expected.ValueKind)
            return false;

        return actual.ValueKind switch
        {
            JsonValueKind.String => string.Equals(actual.GetString(), expected.GetString(), StringComparison.Ordinal),
            JsonValueKind.Number => CompareNumbers(actual, expected) == 0,
            JsonValueKind.True or JsonValueKind.False => actual.ValueKind == expected.ValueKind,
            JsonValueKind.Null => true,
            _ => string.Equals(actual.GetRawText(), expected.GetRawText(), StringComparison.Ordinal)
        };
    }

    private static int? CompareNumbers(JsonElement actual, JsonElement expected)
    {
        if (actual.ValueKind != JsonValueKind.Number || expected.ValueKind != JsonValueKind.Number)
            return null;

        return actual.GetDouble().CompareTo(expected.GetDouble());
    }

    private static bool ContainsString(JsonElement actual, JsonElement expected)
    {
        if (actual.ValueKind != JsonValueKind.Array || expected.ValueKind != JsonValueKind.String)
            return false;

        var expectedValue = expected.GetString();
        return actual.EnumerateArray().Any(item =>
            item.ValueKind == JsonValueKind.String &&
            string.Equals(item.GetString(), expectedValue, StringComparison.Ordinal));
    }
}

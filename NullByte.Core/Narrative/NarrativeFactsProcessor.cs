using NullByte.Core.Conditions;
using NullByte.Core.Facts;
using NullByte.Core.GameRuntime.Simulation;
using NullByte.Core.Gameplay;
using NullByte.Domain;
using NullByte.Domain.Facts;
using System.Text.Json;

namespace NullByte.Core.Narrative;

/// <summary>Turns matching gameplay facts into durable authored narrative deliveries.</summary>
public sealed class NarrativeFactsProcessor : IFactsProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly NarrativeCatalog catalog;
    private readonly NarrativeDeliveryQueue queue;
    private readonly CapabilityAvailability capabilities;

    public NarrativeFactsProcessor(
        NarrativeCatalog catalog,
        NarrativeDeliveryQueue queue,
        CapabilityAvailability capabilities)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(capabilities);
        this.catalog = catalog;
        this.queue = queue;
        this.capabilities = capabilities;
    }

    public void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(context);
        if (facts.Count == 0)
            return;

        foreach (var fact in facts)
        {
            var definitions = catalog.Events.Where(item =>
                item.FactId.Equals(fact.Id, StringComparison.Ordinal));
            var payload = JsonSerializer.SerializeToElement(fact, fact.GetType(), JsonOptions);

            foreach (var definition in definitions)
            {
                if (definition.MilestoneId is not null &&
                    !state.Progression.HasCompletedMilestone(definition.MilestoneId))
                    continue;
                if (!MatchesFilters(payload, definition.Filters) ||
                    !IsConditionMet(state, definition.Requirements))
                    continue;

                var message = Render(definition.Message, payload);
                queue.Enqueue(definition, message);
            }
        }
    }

    private bool IsConditionMet(GameState state, GameCondition? condition) =>
        condition switch
        {
            null => true,
            AllOfGameCondition all => all.Conditions.All(child => IsConditionMet(state, child)),
            AnyOfGameCondition any => any.Conditions.Any(child => IsConditionMet(state, child)),
            NotGameCondition not => !IsConditionMet(state, not.Condition),
            CapabilityAvailableGameCondition capability => capabilities.IsAvailable(state, capability.CapabilityId),
            MilestoneCompletedGameCondition milestone => state.Progression.HasCompletedMilestone(milestone.MilestoneId),
            ProgramOwnedGameCondition program => state.Player.OwnsProgram(program.ProgramId),
            // These state collections are added in the discovery and dialogue increments.
            DiscoveryReadGameCondition or DialogueEntryCompletedGameCondition or DialogueChoiceRecordedGameCondition => false,
            _ => false
        };

    private static bool MatchesFilters(JsonElement payload, IReadOnlyList<FactPayloadFilter> filters) =>
        filters.All(filter =>
        {
            if (!payload.TryGetProperty(filter.Field, out var actual))
                return false;

            return filter.Operator switch
            {
                FactPayloadFilterOperator.Equals => AreEqual(actual, filter.Value),
                FactPayloadFilterOperator.NotEquals => !AreEqual(actual, filter.Value),
                FactPayloadFilterOperator.GreaterThan => CompareNumbers(actual, filter.Value) is > 0,
                FactPayloadFilterOperator.LessThan => CompareNumbers(actual, filter.Value) is < 0,
                FactPayloadFilterOperator.Contains => actual.ValueKind == JsonValueKind.Array &&
                    filter.Value.ValueKind == JsonValueKind.String &&
                    actual.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.String &&
                        string.Equals(item.GetString(), filter.Value.GetString(), StringComparison.Ordinal)),
                _ => false
            };
        });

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

    private static int? CompareNumbers(JsonElement actual, JsonElement expected) =>
        actual.ValueKind == JsonValueKind.Number && expected.ValueKind == JsonValueKind.Number
            ? actual.GetDouble().CompareTo(expected.GetDouble())
            : null;

    private static string Render(string template, JsonElement payload) =>
        System.Text.RegularExpressions.Regex.Replace(template, @"\{(?<field>[A-Za-z][A-Za-z0-9_]*)\}", match =>
        {
            if (!payload.TryGetProperty(match.Groups["field"].Value, out var value))
                return match.Value;
            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString() ?? string.Empty,
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Null => string.Empty,
                _ => value.ToString()
            };
        });
}

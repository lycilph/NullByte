using NullByte.Content.Conditions;

namespace NullByte.Content.Progression;

/// <summary>
/// Validates progression definitions and their cross-references.
/// Fact identifiers are checked against the code-owned fact vocabulary by a later integration layer.
/// </summary>
public sealed class ProgressionContentValidator
{
    private readonly ConditionDefinitionValidator _conditionValidator = new();

    public IReadOnlyList<ProgressionContentValidationError> Validate(ProgressionContentDefinition progression)
    {
        ArgumentNullException.ThrowIfNull(progression);

        List<ProgressionContentValidationError> errors = [];
        Dictionary<string, string> definitionKinds = new(StringComparer.Ordinal);
        HashSet<string> capabilityIds = new(StringComparer.Ordinal);
        HashSet<string> milestoneIds = new(StringComparer.Ordinal);
        HashSet<string> programIds = new(StringComparer.Ordinal);

        var capabilities = progression.Capabilities ?? [];
        var systems = progression.Systems ?? [];
        var milestones = progression.Milestones ?? [];
        var programs = progression.Programs ?? [];

        Register(progression.Capabilities, "capability", "capabilities", capabilityIds,
            capability => capability.Id, capability => capability.Name);
        Register(progression.Systems, "system", "systems", null,
            system => system.Id, system => system.Name);
        Register(progression.Milestones, "milestone", "milestones", milestoneIds,
            milestone => milestone.Id, milestone => milestone.Name);
        Register(progression.Programs, "program", "programs", programIds,
            program => program.Id, program => program.Name);

        for (var index = 0; index < capabilities.Count; index++)
        {
            var capability = capabilities[index];
            if (capability?.UnlockCondition is not { } condition)
                continue;

            var conditionPath = $"capabilities[{index}].unlockCondition";
            ValidateConditionStructure(condition, conditionPath);
            ValidateConditionReferences(condition, conditionPath, allowCapabilityConditions: false);
        }

        for (var index = 0; index < milestones.Count; index++)
        {
            var milestone = milestones[index];
            if (milestone is null)
                continue;

            var path = $"milestones[{index}]";
            if (string.IsNullOrWhiteSpace(milestone.FactId))
                Add("progression.fact.required", $"{path}.factId", "Gameplay fact identifier is required.");

            if (milestone.Filters is null)
            {
                Add("progression.collection.required", $"{path}.filters", "Fact filter collection is required.");
            }
            else
            {
                for (var filterIndex = 0; filterIndex < milestone.Filters.Count; filterIndex++)
                {
                    var filter = milestone.Filters[filterIndex];
                    var filterPath = $"{path}.filters[{filterIndex}]";
                    if (filter is null)
                    {
                        Add("progression.definition.required", filterPath, "A fact payload filter is required.");
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(filter.Field))
                        Add("progression.fact.filter.field.required", $"{filterPath}.field", "Fact payload field is required.");
                    if (filter.Operator is null ||
                        !(filter.Operator.Equals("equals", StringComparison.OrdinalIgnoreCase) ||
                          filter.Operator.Equals("notEquals", StringComparison.OrdinalIgnoreCase) ||
                          filter.Operator.Equals("greaterThan", StringComparison.OrdinalIgnoreCase) ||
                          filter.Operator.Equals("lessThan", StringComparison.OrdinalIgnoreCase) ||
                          filter.Operator.Equals("contains", StringComparison.OrdinalIgnoreCase)))
                    {
                        Add("progression.fact.filter.operator.invalid", $"{filterPath}.operator",
                            "Fact filter operator is not supported.");
                    }
                    if (filter.Value.ValueKind is System.Text.Json.JsonValueKind.Undefined or System.Text.Json.JsonValueKind.Null)
                        Add("progression.fact.filter.value.required", $"{filterPath}.value", "Fact filter value is required.");
                }
            }

            if (milestone.GrantedCapabilityIds is null)
            {
                Add("progression.collection.required", $"{path}.grantedCapabilityIds",
                    "Granted capability collection is required.");
            }
            else
            {
                ValidateCapabilityReferences(
                    milestone.GrantedCapabilityIds,
                    $"{path}.grantedCapabilityIds",
                    requireAtLeastOne: false);
            }
        }

        for (var index = 0; index < systems.Count; index++)
        {
            var system = systems[index];
            if (system is null)
                continue;

            if (system.CapabilityIds is null)
            {
                Add("progression.collection.required", $"systems[{index}].capabilityIds",
                    "Capability reference collection is required.");
                continue;
            }

            ValidateCapabilityReferences(
                system.CapabilityIds,
                $"systems[{index}].capabilityIds",
                requireAtLeastOne: false);
        }

        for (var index = 0; index < programs.Count; index++)
        {
            var program = programs[index];
            if (program is null)
                continue;

            if (program.Price < 0)
                Add("progression.program.price.invalid", $"programs[{index}].price", "Program price cannot be negative.");

            if (program.GrantedCapabilityIds is null)
            {
                Add("progression.collection.required", $"programs[{index}].grantedCapabilityIds",
                    "Granted capability collection is required.");
            }
            else
            {
                ValidateCapabilityReferences(
                    program.GrantedCapabilityIds,
                    $"programs[{index}].grantedCapabilityIds",
                    requireAtLeastOne: true);
            }

            if (program.PurchaseCondition is { } purchaseCondition)
            {
                var conditionPath = $"programs[{index}].purchaseCondition";
                ValidateConditionStructure(purchaseCondition, conditionPath);
                ValidateConditionReferences(purchaseCondition, conditionPath, allowCapabilityConditions: true);
            }
        }

        return errors;

        void Register<T>(
            IReadOnlyList<T?>? definitions,
            string kind,
            string collectionPath,
            ISet<string>? kindIds,
            Func<T, string> getId,
            Func<T, string> getName)
            where T : class
        {
            if (definitions is null)
            {
                Add("progression.collection.required", collectionPath, $"The {kind} collection is required.");
                return;
            }

            for (var index = 0; index < definitions.Count; index++)
            {
                var definition = definitions[index];
                var path = $"{collectionPath}[{index}]";

                if (definition is null)
                {
                    Add("progression.definition.required", path, $"A {kind} definition is required.");
                    continue;
                }

                var id = getId(definition);
                if (string.IsNullOrWhiteSpace(id))
                {
                    Add("progression.id.required", $"{path}.id", $"{kind} identifier is required.");
                }
                else
                {
                    if (!definitionKinds.TryAdd(id, kind))
                        Add("progression.id.duplicate", $"{path}.id", $"Identifier '{id}' is already used by another progression definition.");

                    kindIds?.Add(id);
                }

                if (string.IsNullOrWhiteSpace(getName(definition)))
                    Add("progression.name.required", $"{path}.name", $"{kind} name is required.");
            }
        }

        void ValidateCapabilityReferences(
            IReadOnlyList<string?> references,
            string path,
            bool requireAtLeastOne)
        {
            if (requireAtLeastOne && references.Count == 0)
            {
                Add("progression.capability.grant.required", path, "A program must grant at least one capability.");
                return;
            }

            HashSet<string> seen = new(StringComparer.Ordinal);
            for (var index = 0; index < references.Count; index++)
            {
                var capabilityId = references[index];
                var referencePath = $"{path}[{index}]";

                if (string.IsNullOrWhiteSpace(capabilityId))
                {
                    Add("progression.reference.required", referencePath, "Capability identifier is required.");
                    continue;
                }

                if (!seen.Add(capabilityId))
                    Add("progression.reference.duplicate", referencePath, $"Capability '{capabilityId}' is listed more than once.");

                if (!capabilityIds.Contains(capabilityId))
                    Add("progression.capability.unknown", referencePath, $"Capability '{capabilityId}' does not exist.");
            }
        }

        void ValidateConditionStructure(ConditionDefinition condition, string path)
        {
            foreach (var error in _conditionValidator.Validate(condition))
                Add(error.Code, CombinePath(path, error.Path), error.Message);
        }

        void ValidateConditionReferences(ConditionDefinition condition, string path, bool allowCapabilityConditions, int depth = 0)
        {
            if (depth > ConditionDefinitionValidator.MaximumNestingDepth)
                return;

            switch (condition)
            {
                case MilestoneCompletedConditionDefinition milestone:
                    if (!string.IsNullOrWhiteSpace(milestone.MilestoneId) && !milestoneIds.Contains(milestone.MilestoneId))
                    {
                        Add("progression.milestone.unknown", $"{path}.milestoneId",
                            $"Milestone '{milestone.MilestoneId}' does not exist.");
                    }
                    break;

                case CapabilityAvailableConditionDefinition capability:
                    if (!allowCapabilityConditions)
                    {
                        Add("progression.condition.type.notAllowed", path,
                            "Capability availability conditions cannot be used to unlock other capabilities.");
                    }
                    else if (!string.IsNullOrWhiteSpace(capability.CapabilityId) && !capabilityIds.Contains(capability.CapabilityId))
                    {
                        Add("progression.capability.unknown", $"{path}.capabilityId",
                            $"Capability '{capability.CapabilityId}' does not exist.");
                    }
                    break;

                case ProgramOwnedConditionDefinition program:
                    if (!string.IsNullOrWhiteSpace(program.ProgramId) && !programIds.Contains(program.ProgramId))
                    {
                        Add("progression.program.unknown", $"{path}.programId",
                            $"Program '{program.ProgramId}' does not exist.");
                    }
                    break;

                case DiscoveryReadConditionDefinition or
                     DialogueEntryCompletedConditionDefinition or
                     DialogueChoiceRecordedConditionDefinition:
                    Add("progression.condition.type.notAllowed", path,
                        "Discovery and dialogue conditions cannot be used in progression unlock or purchase conditions.");
                    break;

                case AllOfConditionDefinition { Conditions: { } allOfConditions }:
                    for (var index = 0; index < allOfConditions.Count; index++)
                    {
                        if (allOfConditions[index] is { } child)
                            ValidateConditionReferences(child, $"{path}.conditions[{index}]", allowCapabilityConditions, depth + 1);
                    }
                    break;

                case AnyOfConditionDefinition { Conditions: { } anyOfConditions }:
                    for (var index = 0; index < anyOfConditions.Count; index++)
                    {
                        if (anyOfConditions[index] is { } child)
                            ValidateConditionReferences(child, $"{path}.conditions[{index}]", allowCapabilityConditions, depth + 1);
                    }
                    break;

                case NotConditionDefinition { Condition: { } child }:
                    ValidateConditionReferences(child, $"{path}.condition", allowCapabilityConditions, depth + 1);
                    break;
            }
        }

        void Add(string code, string path, string message) =>
            errors.Add(new ProgressionContentValidationError(code, path, message));
    }

    private static string CombinePath(string prefix, string conditionPath) =>
        conditionPath == "$" ? prefix : $"{prefix}{conditionPath[1..]}";
}

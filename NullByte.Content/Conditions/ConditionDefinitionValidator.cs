namespace NullByte.Content.Conditions;

/// <summary>
/// Validates the structure and required references of a condition definition.
/// Cross-content reference checks and context-specific condition policies are performed
/// when the owning content definitions are introduced.
/// </summary>
public sealed class ConditionDefinitionValidator
{
    public const int MaximumNestingDepth = 16;
    public IReadOnlyList<ConditionValidationError> Validate(ConditionDefinition? condition)
    {
        List<ConditionValidationError> errors = [];

        if (condition is null)
        {
            Add("condition.required", "$", "Condition is required.");
            return errors;
        }

        ValidateCondition(condition, "$", 0);
        return errors;

        void ValidateCondition(ConditionDefinition? current, string path, int depth)
        {
            if (depth > MaximumNestingDepth)
            {
                Add("condition.depth.exceeded", path,
                    $"Condition nesting cannot exceed {MaximumNestingDepth} levels.");
                return;
            }

            switch (current)
            {
                case null:
                    Add("condition.required", path, "Condition is required.");
                    break;

                case AllOfConditionDefinition allOf:
                    ValidateChildren(allOf.Conditions, path, depth);
                    break;

                case AnyOfConditionDefinition anyOf:
                    ValidateChildren(anyOf.Conditions, path, depth);
                    break;

                case NotConditionDefinition not:
                    ValidateCondition(not.Condition, $"{path}.condition", depth + 1);
                    break;

                case CapabilityAvailableConditionDefinition capability:
                    ValidateRequiredId(capability.CapabilityId, $"{path}.capabilityId");
                    break;

                case MilestoneCompletedConditionDefinition milestone:
                    ValidateRequiredId(milestone.MilestoneId, $"{path}.milestoneId");
                    break;

                case ProgramOwnedConditionDefinition program:
                    ValidateRequiredId(program.ProgramId, $"{path}.programId");
                    break;

                case DiscoveryReadConditionDefinition discovery:
                    ValidateRequiredId(discovery.DiscoveryId, $"{path}.discoveryId");
                    break;

                case DialogueEntryCompletedConditionDefinition entry:
                    ValidateRequiredId(entry.EntryId, $"{path}.entryId");
                    break;

                case DialogueChoiceRecordedConditionDefinition choice:
                    ValidateRequiredId(choice.EntryId, $"{path}.entryId");
                    ValidateRequiredId(choice.ReplyId, $"{path}.replyId");
                    break;

                default:
                    Add("condition.type.unsupported", path, $"Condition type '{current.GetType().Name}' is not supported.");
                    break;
            }
        }

        void ValidateChildren(IReadOnlyList<ConditionDefinition?>? children, string path, int depth)
        {
            if (children is null || children.Count == 0)
            {
                Add("condition.children.required", $"{path}.conditions", "At least one child condition is required.");
                return;
            }

            for (var index = 0; index < children.Count; index++)
            {
                ValidateCondition(children[index], $"{path}.conditions[{index}]", depth + 1);
            }
        }

        void ValidateRequiredId(string id, string path)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                Add("condition.reference.required", path, "Reference identifier is required.");
            }
        }

        void Add(string code, string path, string message) =>
            errors.Add(new ConditionValidationError(code, path, message));
    }
}

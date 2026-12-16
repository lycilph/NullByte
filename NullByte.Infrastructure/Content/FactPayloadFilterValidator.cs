using NullByte.Content.Conditions;
using NullByte.Core.Gameplay;
using System.Text.Json;

namespace NullByte.Infrastructure.Content;

internal sealed record FactPayloadFilterValidationError(string Code, string Path, string Message);

internal static class FactPayloadFilterValidator
{
    public static IReadOnlyList<FactPayloadFilterValidationError> Validate(
        string factId,
        IReadOnlyList<FactPayloadFilterDefinition?>? filters,
        string path,
        IGameFactVocabulary factVocabulary,
        string codePrefix)
    {
        ArgumentNullException.ThrowIfNull(factVocabulary);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(codePrefix);

        List<FactPayloadFilterValidationError> errors = [];
        if (filters is null)
            return errors;

        var fields = factVocabulary.GetPayloadFields(factId);
        for (var index = 0; index < filters.Count; index++)
        {
            var filter = filters[index];
            if (filter is null)
                continue;

            var filterPath = $"{path}[{index}]";
            if (string.IsNullOrWhiteSpace(filter.Field) || !fields.TryGetValue(filter.Field, out var fieldType))
            {
                errors.Add(new FactPayloadFilterValidationError(
                    $"{codePrefix}.filter.field.unknown",
                    $"{filterPath}.field",
                    $"Filter field '{filter.Field}' is not declared by fact '{factId}'."));
                continue;
            }

            if (!IsCompatibleFilter(filter, fieldType))
            {
                errors.Add(new FactPayloadFilterValidationError(
                    $"{codePrefix}.filter.value.invalid",
                    $"{filterPath}.value",
                    $"Filter value or operator is incompatible with fact field '{filter.Field}' ({fieldType})."));
            }
        }

        return errors;
    }

    private static bool IsCompatibleFilter(FactPayloadFilterDefinition filter, string fieldType)
    {
        var value = filter.Value;
        var operation = filter.Operator;

        if (fieldType == "array")
            return false;

        if (fieldType == "stringArray")
            return string.Equals(operation, "contains", StringComparison.OrdinalIgnoreCase) &&
                   value.ValueKind == JsonValueKind.String;

        if (string.Equals(operation, "contains", StringComparison.OrdinalIgnoreCase))
            return false;

        if (string.Equals(operation, "greaterThan", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(operation, "lessThan", StringComparison.OrdinalIgnoreCase))
        {
            return fieldType is "integer" or "decimal" or "number" &&
                   value.ValueKind == JsonValueKind.Number &&
                   (fieldType switch
                   {
                       "integer" => value.TryGetInt64(out _),
                       "decimal" => value.TryGetDecimal(out _),
                       _ => value.TryGetDouble(out _)
                   });
        }

        return fieldType switch
        {
            "string" or "nullableString" => value.ValueKind == JsonValueKind.String,
            "guid" => value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out _),
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
            "decimal" => value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out _),
            "number" => value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out _),
            _ => false
        };
    }
}

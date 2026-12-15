using System.Text.Json;

namespace NullByte.Core.Conditions;

public enum FactPayloadFilterOperator
{
    Equals,
    NotEquals,
    GreaterThan,
    LessThan,
    Contains
}

public sealed record FactPayloadFilter(
    string Field,
    FactPayloadFilterOperator Operator,
    JsonElement Value);

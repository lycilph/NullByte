using NullByte.Domain.Facts;
using System.Reflection;

namespace NullByte.Core.Gameplay;

/// <summary>Exposes the code-owned fact vocabulary to content-loading adapters.</summary>
public interface IGameFactVocabulary
{
    bool IsKnown(string? factId);

    IReadOnlyDictionary<string, string> GetPayloadFields(string factId);
}

/// <summary>Core implementation backed by the Domain fact contracts.</summary>
public sealed class GameFactVocabulary : IGameFactVocabulary
{
    /// <summary>All registered fact identifiers, derived from the code-owned identifier constants.</summary>
    public static IReadOnlyList<string> KnownFactIds { get; } =
        typeof(GameFactIds)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => field.GetRawConstantValue() as string)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Order(StringComparer.Ordinal)
            .ToArray();

    public bool IsKnown(string? factId) => GameFactIds.IsKnown(factId);

    public IReadOnlyDictionary<string, string> GetPayloadFields(string factId) =>
        GameFactPayloadSchemas.GetFields(factId);
}

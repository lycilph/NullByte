using NullByte.Domain.Facts;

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
    public bool IsKnown(string? factId) => GameFactIds.IsKnown(factId);

    public IReadOnlyDictionary<string, string> GetPayloadFields(string factId) =>
        GameFactPayloadSchemas.GetFields(factId);
}

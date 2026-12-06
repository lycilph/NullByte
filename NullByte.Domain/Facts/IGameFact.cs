namespace NullByte.Domain.Facts;

/// <summary>
/// A typed, immutable description of a meaningful domain occurrence.
/// </summary>
/// <remarks>
/// Fact identifiers are stable code-owned vocabulary entries referenced by authored
/// content. Facts are transient inputs to consequence processing, not event history.
/// Concrete fact records should expose a stable identifier and typed payload.
/// </remarks>
public interface IGameFact
{
    string Id { get; }
}

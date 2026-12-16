using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Catalogs;

/// <summary>Loads authored gameplay balance values without exposing Domain types across the Infrastructure boundary.</summary>
public interface IBalanceConfigProvider
{
    BalanceConfigDefinition Load();
}

/// <summary>Immutable, Core-owned balance values mapped to the Domain configuration during composition.</summary>
public sealed record BalanceConfigDefinition(ImmutableDictionary<string, double> Values);

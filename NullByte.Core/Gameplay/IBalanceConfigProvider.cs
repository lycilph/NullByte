using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay;

/// <summary>Loads the authored balance configuration used to compose a game session.</summary>
public interface IBalanceConfigProvider
{
    BalanceConfig Load();
}

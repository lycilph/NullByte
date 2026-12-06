namespace NullByte.Core.Gameplay;

/// <summary>
/// Supplies validated initial network data to the Core game factory.
/// </summary>
public interface IInitialNetworkProvider
{
    InitialNetworkDefinition Load();
}

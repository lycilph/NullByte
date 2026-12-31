namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;

/// <summary>Interaction-neutral point in graph or minimap coordinates.</summary>
public readonly record struct NetworkMapPoint(double X, double Y);

/// <summary>Directions used for keyboard traversal over graph adjacency.</summary>
public enum NetworkMapDirection
{
    Left,
    Right,
    Up,
    Down
}

/// <summary>Sort orders offered by the Recon List.</summary>
public enum NetworkMapSortMode
{
    Distance,
    Name,
    RootFirst,
    BackdoorFirst,
    PortsReadyFirst,
    MostNeighbours
}

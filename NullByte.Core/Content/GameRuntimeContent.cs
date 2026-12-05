namespace NullByte.Core.Content;

/// <summary>
/// Content-layer-independent runtime definitions used to create a new game state.
/// These are immutable application inputs, not live Domain entities.
/// </summary>
public sealed record GameRuntimeContent(
    string ContentId,
    string ContentVersion,
    IReadOnlyList<GameRuntimeServerDefinition> Servers,
    IReadOnlyList<GameRuntimeConnectionDefinition> Connections);

public sealed record GameRuntimeServerDefinition(
    string Hostname,
    decimal MaximumMoney,
    decimal StartingMoney,
    double MinimumSecurity,
    double StartingSecurity,
    double MaximumRam,
    bool HasRootAccess);

public sealed record GameRuntimeConnectionDefinition(string FromHostname, string ToHostname);

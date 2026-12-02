namespace NullByte.Core.Services;

public sealed record NetworkAnalyzeResult(
    bool Succeeded,
    string FailureMessage,
    string Hostname,
    bool HasRootAccess,
    bool HasBackdoor,
    int RequiredHackingLevel,
    double Money,
    double MaximumMoney,
    double Security,
    double MinimumSecurity,
    double Growth,
    double UsedRam,
    double MaximumRam,
    int RequiredPorts,
    IReadOnlyList<PortStatus> Ports)
{
    /// <summary>How many of the server's ports are open.</summary>
    public int OpenPortCount => Ports.Count(port => port.IsOpen);

    public static NetworkAnalyzeResult Failed(string msg) => new(false, msg, "", false, false, 0, 0, 0, 0, 0, 0, 0, 0, 0, []);
}

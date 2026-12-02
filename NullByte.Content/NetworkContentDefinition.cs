namespace NullByte.Content;

public sealed class NetworkContentDefinition
{
    public List<ServerContentDefinition> Servers { get; set; } = [];
    public List<ConnectionContentDefinition> Connections { get; set; } = [];
}

public sealed class ServerContentDefinition
{
    public string Hostname { get; set; } = string.Empty;
    public double MaximumMoney { get; set; }
    public double StartingMoney { get; set; }
    public double BaseDifficulty { get; set; }
    public double MinimumSecurity { get; set; }
    public double StartingSecurity { get; set; }
    public int RequiredHackingLevel { get; set; }
    public double GrowthParameter { get; set; }
    public double MaximumRam { get; set; }
    public bool HasRootAccess { get; set; }

    /// <summary>The IDs of the ports this server exposes.</summary>
    public List<string> Ports { get; set; } = [];

    /// <summary>How many exposed ports must be open before the server can be nuked.</summary>
    public int RequiredPorts { get; set; }
}

public sealed class ConnectionContentDefinition
{
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
}

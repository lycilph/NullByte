namespace NullByte.Core.Gameplay.CloudServers;

/// <summary>Outcome of a successful cloud-server purchase, upgrade or rename.</summary>
public sealed record CloudServerResult(Guid ServerId, string Hostname, int RamGb, decimal Cost);

/// <summary>Purchases a cloud server at the requested supported RAM tier.</summary>
public sealed record PurchaseCloudServerCommand(string Hostname, int RamGb) : ICommand<CloudServerResult>;

/// <summary>Upgrades a cloud server to its next RAM tier.</summary>
public sealed record UpgradeCloudServerCommand(Guid ServerId) : ICommand<CloudServerResult>;

/// <summary>Renames a cloud server without changing its identity.</summary>
public sealed record RenameCloudServerCommand(Guid ServerId, string NewHostname) : ICommand<CloudServerResult>;

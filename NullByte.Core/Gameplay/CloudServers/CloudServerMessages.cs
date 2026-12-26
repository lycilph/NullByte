using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.CloudServers;

public sealed record PurchaseCloudServerCommand(string Hostname, int RamGb) : ICommand<CloudServerResult>;

public sealed record UpgradeCloudServerCommand(ServerId ServerId) : ICommand<CloudServerResult>;

public sealed record RenameCloudServerCommand(ServerId ServerId, string NewHostname) : ICommand<CloudServerResult>;

public sealed record GetCloudServersQuery : IQuery<CloudServersQueryResult>;

public sealed record CloudServerResult(ServerId ServerId, string Hostname, int RamGb, decimal Cost);

public sealed record CloudServerPurchased(ServerId ServerId, string Hostname, int RamGb, decimal Cost) : GameEvent;

public sealed record CloudServerUpgraded(
    ServerId ServerId,
    string Hostname,
    int PreviousRamGb,
    int RamGb,
    decimal Cost) : GameEvent;

public sealed record CloudServerRenamed(ServerId ServerId, string Hostname, string PreviousHostname) : GameEvent;

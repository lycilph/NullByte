using NullByte.Core.Contracts;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Hardware;

public sealed record PurchaseHardwareCommand(string HardwareId) : ICommand<HardwarePurchaseResult>;

public sealed record HardwarePurchaseResult(
    string HardwareId,
    decimal Price,
    HardwareOwnershipScope OwnershipScope);

public sealed record GetHardwareCatalogQuery : IQuery<HardwareCatalogQueryResult>;

public sealed record HardwarePurchased(
    string HardwareId,
    decimal Price,
    HardwareOwnershipScope OwnershipScope) : GameEvent;

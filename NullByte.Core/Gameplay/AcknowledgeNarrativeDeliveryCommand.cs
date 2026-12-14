using NullByte.Domain;

namespace NullByte.Core.Gameplay;

/// <summary>Confirms that a presentation host has accepted a pending narrative delivery.</summary>
public sealed record AcknowledgeNarrativeDeliveryCommand(string DeliveryId) : ICommand<bool>;

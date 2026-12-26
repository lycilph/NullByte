using NullByte.Core.Content;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Hardware;

internal sealed class HardwareState : IHardwareStateView
{
    private readonly HashSet<string> permanentOwned = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> runOwned = new(StringComparer.OrdinalIgnoreCase);

    public ImmutableArray<string> EffectiveOwned =>
        permanentOwned
            .Concat(runOwned)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.Ordinal)
            .ToImmutableArray();

    public bool IsOwned(string hardwareId) =>
        permanentOwned.Contains(hardwareId) || runOwned.Contains(hardwareId);

    public ImmutableArray<string> GetPresentationUnlocks(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        return content.Hardware
            .Where(definition => IsOwned(definition.Id))
            .SelectMany(definition => definition.Effects.OfType<UnlockPresentationEffect>())
            .Select(effect => effect.FeatureId)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToImmutableArray();
    }

    public HardwareAvailability GetAvailability(HardwareDefinition definition, decimal money)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (IsOwned(definition.Id))
            return HardwareAvailability.AlreadyOwned;
        if (!definition.Prerequisites.IsDefaultOrEmpty &&
            definition.Prerequisites.Any(prerequisite => !IsOwned(prerequisite)))
            return HardwareAvailability.MissingPrerequisites;
        return money < definition.Price
            ? HardwareAvailability.InsufficientFunds
            : HardwareAvailability.Available;
    }

    public bool Add(HardwareOwnershipScope scope, string hardwareId) => Owned(scope).Add(hardwareId);

    internal static void ValidateSnapshot(SnapshotHardware? hardware, SnapshotValidationContext context)
    {
        if (hardware is null)
            throw new ArgumentException("Save snapshot is missing hardware state.");
        if (hardware.PermanentOwned.IsDefault || hardware.RunOwned.IsDefault)
            throw new ArgumentException("Save snapshot is missing hardware ownership collections.");

        var definitions = context.Content.Hardware.ToDictionary(
            definition => definition.Id,
            StringComparer.OrdinalIgnoreCase);

        ValidateHardwareScope(hardware.PermanentOwned, HardwareOwnershipScope.Permanent, definitions, "permanent");
        ValidateHardwareScope(hardware.RunOwned, HardwareOwnershipScope.Run, definitions, "run");
    }

    private static void ValidateHardwareScope(
        ImmutableArray<string> hardwareIds,
        HardwareOwnershipScope expectedScope,
        IReadOnlyDictionary<string, HardwareDefinition> definitions,
        string scopeName)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hardwareId in hardwareIds)
        {
            if (string.IsNullOrWhiteSpace(hardwareId))
                throw new ArgumentException($"Save snapshot contains an empty {scopeName} hardware ID.");
            if (!definitions.TryGetValue(hardwareId, out var definition))
                throw new ArgumentException($"Save snapshot references unknown hardware '{hardwareId}'.");
            if (definition.OwnershipScope != expectedScope)
            {
                throw new ArgumentException(
                    $"Save snapshot lists hardware '{hardwareId}' with the wrong ownership scope.");
            }
            if (!seen.Add(hardwareId))
                throw new ArgumentException($"Save snapshot contains duplicate {scopeName} hardware '{hardwareId}'.");
        }
    }

    public SnapshotHardware Capture() => new(
        permanentOwned.Order(StringComparer.Ordinal).ToImmutableArray(),
        runOwned.Order(StringComparer.Ordinal).ToImmutableArray());

    public void Restore(SnapshotHardware snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        permanentOwned.Clear();
        runOwned.Clear();
        foreach (var hardwareId in snapshot.PermanentOwned)
            permanentOwned.Add(hardwareId);
        foreach (var hardwareId in snapshot.RunOwned)
            runOwned.Add(hardwareId);
    }

    public ImmutableArray<string> CapturePermanent() =>
        permanentOwned.Order(StringComparer.Ordinal).ToImmutableArray();

    public void ReplacePermanent(ImmutableArray<string> hardwareIds)
    {
        if (hardwareIds.IsDefault)
            throw new ArgumentException("Permanent hardware IDs cannot be default.", nameof(hardwareIds));

        permanentOwned.Clear();
        runOwned.Clear();
        foreach (var hardwareId in hardwareIds)
            permanentOwned.Add(hardwareId);
    }

    private HashSet<string> Owned(HardwareOwnershipScope scope) => scope switch
    {
        HardwareOwnershipScope.Permanent => permanentOwned,
        HardwareOwnershipScope.Run => runOwned,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Unknown hardware ownership scope.")
    };
}

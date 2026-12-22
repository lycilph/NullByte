using NullByte.Core.Persistence;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Hardware;

internal sealed class HardwareState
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

    public bool Add(HardwareOwnershipScope scope, string hardwareId) => Owned(scope).Add(hardwareId);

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

using NullByte.Core.Content;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Programs;

internal sealed class ProgramState : IProgramStateView
{
    private readonly HashSet<string> owned = new(StringComparer.OrdinalIgnoreCase);

    public ImmutableArray<string> Owned => owned
        .Order(StringComparer.Ordinal)
        .ToImmutableArray();

    public bool IsOwned(string programId) => owned.Contains(programId);

    public ProgramAvailability GetAvailability(ProgramDefinition definition, decimal money)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (IsOwned(definition.Id))
            return ProgramAvailability.AlreadyOwned;
        return money < definition.Price
            ? ProgramAvailability.InsufficientFunds
            : ProgramAvailability.Available;
    }

    public bool OwnsOpenerFor(GameContent content, ServerPort port)
    {
        ArgumentNullException.ThrowIfNull(content);

        return !content.Programs.IsDefaultOrEmpty &&
            content.Programs.Any(program =>
                program is not null &&
                IsOwned(program.Id) &&
                program.Effects.Any(effect =>
                    effect is OpenServerPortEffect open &&
                    open.Port == port));
    }

    public bool Add(string programId) => owned.Add(programId);

    internal static void ValidateSnapshot(SnapshotPrograms? programs, SnapshotValidationContext context)
    {
        if (programs is null)
            throw new ArgumentException("Save snapshot is missing program state.");
        if (programs.Owned.IsDefault)
            throw new ArgumentException("Save snapshot is missing owned programs.");

        var known = context.Content.Programs
            .Where(program => program is not null)
            .Select(program => program.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var programId in programs.Owned)
        {
            if (string.IsNullOrWhiteSpace(programId))
                throw new ArgumentException("Save snapshot contains an empty program ID.");
            if (!known.Contains(programId))
                throw new ArgumentException($"Save snapshot references unknown program '{programId}'.");
            if (!seen.Add(programId))
                throw new ArgumentException($"Save snapshot contains duplicate program '{programId}'.");
        }
    }

    public SnapshotPrograms Capture() => new(Owned);

    public void Restore(SnapshotPrograms snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        owned.Clear();
        foreach (var programId in snapshot.Owned)
            owned.Add(programId);
    }

    public ImmutableArray<string> CapturePermanent() => Owned;

    public void ReplacePermanent(ImmutableArray<string> programIds)
    {
        if (programIds.IsDefault)
            throw new ArgumentException("Permanent program IDs cannot be default.", nameof(programIds));

        owned.Clear();
        foreach (var programId in programIds)
            owned.Add(programId);
    }
}

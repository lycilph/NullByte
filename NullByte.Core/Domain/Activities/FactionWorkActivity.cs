using System.Diagnostics;
using NullByte.Core.Domain.Progression;

namespace NullByte.Core.Domain.Activities;

/// <summary>
/// Doing work for a faction, to earn its reputation.
/// </summary>
/// <remarks>
/// The favor is the player's favor with the faction when the work began. It only changes when
/// augmentations are installed, which ends every activity, so it is the same for the whole run.
/// </remarks>
[DebuggerDisplay("{Faction.Name} / {Kind}, Mode: {Mode}")]
public sealed class FactionWorkActivity : Activity
{
    public FactionWorkActivity(FactionDefinition faction, FactionWorkKind kind, double favor, ActivityMode mode) : base(mode)
    {
        Faction = faction ?? throw new ArgumentNullException(nameof(faction));

        if (!faction.WorkKinds.Contains(kind))
            throw new ArgumentException($"'{faction.Name}' has no {kind.ToString().ToLowerInvariant()} work.", nameof(kind));

        if (!double.IsFinite(favor) || favor < 0)
            throw new ArgumentOutOfRangeException(nameof(favor), favor, "Favor must be finite and non-negative.");

        Kind = kind;
        Favor = favor;
    }

    public FactionDefinition Faction { get; }

    public FactionWorkKind Kind { get; }

    /// <summary>The favor the player had with the faction when the work began.</summary>
    public double Favor { get; }

    public override string Description => $"Working for {Faction.Name} ({Kind.ToString().ToLowerInvariant()} work)";
}

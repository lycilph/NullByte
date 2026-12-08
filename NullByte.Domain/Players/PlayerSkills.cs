using System.Diagnostics;

namespace NullByte.Domain.Players;

/// <summary>Stores accumulated experience for each player skill.</summary>
[DebuggerDisplay("Hacking XP: {experience[0],nq}")]
public sealed class PlayerSkills
{
    private static readonly int SkillCount = Enum.GetValues<SkillKind>().Length;
    private readonly double[] experience = new double[SkillCount];

    public double GetExperience(SkillKind kind) => experience[IndexOf(kind)];

    public void AddExperience(SkillKind kind, double amount)
    {
        var index = IndexOf(kind);
        if (!double.IsFinite(amount) || amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Experience must be finite and non-negative.");
        experience[index] += amount;
    }

    public void RestoreExperience(SkillKind kind, double amount)
    {
        if (!double.IsFinite(amount) || amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Experience must be finite and non-negative.");
        experience[IndexOf(kind)] = amount;
    }

    private static int IndexOf(SkillKind kind)
    {
        var index = (int)kind;
        if (index < 0 || index >= SkillCount)
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown skill.");
        return index;
    }
}

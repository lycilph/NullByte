namespace NullByte.Core.Gameplay;

/// <summary>Small deterministic generator whose state can later be persisted in save snapshots.</summary>
internal sealed class DeterministicRandom
{
    private ulong state;

    public DeterministicRandom(ulong seed)
    {
        state = seed;
    }

    public ulong State
    {
        get => state;
        set => state = value;
    }

    public double NextDouble()
    {
        state = unchecked(state * 6364136223846793005UL + 1442695040888963407UL);
        return (state >> 11) * (1.0 / 9007199254740992.0);
    }
}

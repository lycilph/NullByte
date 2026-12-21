namespace NullByte.Core.Gameplay.Hardware;

public abstract record HardwareEffect;

public sealed record UnlockPresentationEffect(string FeatureId) : HardwareEffect;

public sealed record GrantProgressionUnlockEffect(string UnlockId) : HardwareEffect;

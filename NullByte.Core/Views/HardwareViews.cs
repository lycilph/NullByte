using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record HardwareView(
    ImmutableArray<string> OwnedHardwareIds,
    ImmutableArray<string> PresentationUnlockIds);

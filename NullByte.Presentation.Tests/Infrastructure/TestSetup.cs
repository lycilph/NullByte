using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Views;
using NullByte.Presentation.Content;

namespace NullByte.Presentation.Tests.Infrastructure;

internal static class TestSetup
{
    private static readonly Lazy<GameSetup> StarterSetup = new(() => new ContentLoader().LoadDefault());

    public static GameSetup Starter => StarterSetup.Value;

    public static HardwareView UnlockedHardware =>
        new(["kestrel-ix"], [PresentationUnlockIds.EnhancedInterface]);
}

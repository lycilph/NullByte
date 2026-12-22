using NullByte.Core.Gameplay;
using NullByte.Presentation.Content;

namespace NullByte.Presentation.Tests.Infrastructure;

internal static class TestSetup
{
    private static readonly Lazy<GameSetup> StarterSetup = new(() => new ContentLoader().LoadDefault());

    public static GameSetup Starter => StarterSetup.Value;
}

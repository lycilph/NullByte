namespace NullByte.Presentation.Tests.Infrastructure;

/// <summary>
/// The content identity used by tests, with a provider that returns it.
/// </summary>
internal static class TestContentIdentity
{
    public const string Id = "nullbyte.default";
    public const string Version = "1.0.0";

    public static IGameContentIdentityProvider Provider { get; } = new FixedProvider(new GameContentIdentity(Id, Version));

    private sealed class FixedProvider(GameContentIdentity identity) : IGameContentIdentityProvider
    {
        public GameContentIdentity Load() => identity;
    }
}

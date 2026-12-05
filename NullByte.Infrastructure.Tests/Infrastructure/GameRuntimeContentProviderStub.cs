using NullByte.Core.Content;

namespace NullByte.Infrastructure.Tests.Infrastructure;

internal sealed class GameRuntimeContentProviderStub : IGameRuntimeContentProvider
{
    private readonly GameRuntimeContent content = new(
        "nullbyte.default",
        "1.0.0",
        [new GameRuntimeServerDefinition("home", 0m, 0m, 1, 1, 8, true)],
        []);

    public Task<GameRuntimeContent> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(content);
    }
}

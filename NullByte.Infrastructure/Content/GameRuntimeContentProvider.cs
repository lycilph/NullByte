using NullByte.Core.Content;

namespace NullByte.Infrastructure.Content;

/// <summary>
/// Adapts validated authored content definitions to Core-owned runtime definitions.
/// </summary>
public sealed class GameRuntimeContentProvider : IGameRuntimeContentProvider
{
    private readonly GameContentLoader loader;

    public GameRuntimeContentProvider(GameContentLoader loader)
    {
        ArgumentNullException.ThrowIfNull(loader);
        this.loader = loader;
    }

    public async Task<GameRuntimeContent> LoadAsync(CancellationToken cancellationToken = default)
    {
        var content = await loader.LoadAsync(cancellationToken).ConfigureAwait(false);

        return new GameRuntimeContent(
            content.ContentId,
            content.ContentVersion,
            content.Network.Servers.Select(server => new GameRuntimeServerDefinition(
                server.Hostname,
                ToMoney(server.MaximumMoney, server.Hostname, nameof(server.MaximumMoney)),
                ToMoney(server.StartingMoney, server.Hostname, nameof(server.StartingMoney)),
                server.MinimumSecurity,
                server.StartingSecurity,
                server.MaximumRam,
                server.HasRootAccess)).ToArray(),
            content.Network.Connections.Select(connection =>
                new GameRuntimeConnectionDefinition(connection.From, connection.To)).ToArray());
    }

    private static decimal ToMoney(double value, string hostname, string property)
    {
        try
        {
            return checked((decimal)value);
        }
        catch (OverflowException exception)
        {
            throw new InvalidDataException(
                $"The authored value '{property}' for server '{hostname}' cannot be represented as a decimal money value.",
                exception);
        }
    }
}

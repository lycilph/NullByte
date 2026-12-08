using System.Text.Json;
using NullByte.Content.Network;
using NullByte.Core.Gameplay;

namespace NullByte.Infrastructure.Content;

/// <summary>Loads authored network content and maps it to Core-owned initial-world DTOs.</summary>
public sealed class NetworkContentProvider : IInitialNetworkProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly string contentPath;

    public NetworkContentProvider()
        : this(Path.Combine(AppContext.BaseDirectory, "Content", "network.json"))
    {
    }

    public NetworkContentProvider(string contentPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentPath);
        this.contentPath = Path.GetFullPath(contentPath);
    }

    public InitialNetworkDefinition Load()
    {
        var json = File.ReadAllText(contentPath);
        var definition = JsonSerializer.Deserialize<NetworkContentDefinition>(json, JsonOptions)
            ?? throw new InvalidDataException("The initial network content is empty.");

        var errors = new NetworkContentValidator().Validate(definition);
        if (errors.Count > 0)
        {
            var details = string.Join(
                Environment.NewLine,
                errors.Select(error => $"{error.Path}: {error.Message}"));
            throw new InvalidDataException($"The initial network content is invalid:{Environment.NewLine}{details}");
        }

        return new InitialNetworkDefinition(
            definition.Servers.Select(server => new InitialServerDefinition(
                server.Hostname,
                (decimal)server.StartingMoney,
                (decimal)server.MaximumMoney,
                server.MinimumSecurity,
                server.StartingSecurity,
                server.MaximumRam,
                server.HasRootAccess)
            {
                IsHomeServer = server.IsHomeServer,
                BaseDifficulty = server.BaseDifficulty,
                RequiredHackingLevel = server.RequiredHackingLevel,
                GrowthParameter = server.GrowthParameter,
                Ports = server.Ports,
                RequiredPorts = server.RequiredPorts
            }).ToArray(),
            definition.Connections.Select(connection => new InitialConnectionDefinition(
                connection.From,
                connection.To)).ToArray());
    }
}

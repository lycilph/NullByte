using NullByte.Content.Network;
using NullByte.Core.Gameplay.Catalogs;
using System.Text.Json;

namespace NullByte.Infrastructure.Content;

/// <summary>Loads authored network content and maps it to Core-owned initial-world DTOs.</summary>
public sealed class NetworkContentProvider : IInitialNetworkProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ContentManifestProvider manifestProvider;

    public NetworkContentProvider()
        : this(new ContentManifestProvider())
    {
    }

    public NetworkContentProvider(string manifestPath)
        : this(new ContentManifestProvider(manifestPath))
    {
    }

    public NetworkContentProvider(ContentManifestProvider manifestProvider)
    {
        ArgumentNullException.ThrowIfNull(manifestProvider);
        this.manifestProvider = manifestProvider;
    }

    public InitialNetworkDefinition Load()
    {
        var contentPath = manifestProvider.GetContentFilePath("network");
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

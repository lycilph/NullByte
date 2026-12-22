using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Files;
using System.Collections.Immutable;

namespace NullByte.Core.Persistence;

internal sealed class SnapshotValidationContext
{
    private readonly Dictionary<string, ServerDefinition> servers;

    public SnapshotValidationContext(GameSetup setup, ImmutableArray<SnapshotDirectory> directories)
    {
        ArgumentNullException.ThrowIfNull(setup);
        Setup = setup;
        Directories = directories;
        servers = setup.Servers.ToDictionary(server => server.Hostname, StringComparer.OrdinalIgnoreCase);
    }

    public GameSetup Setup { get; }

    public GameContent Content => Setup.Content;

    public ImmutableArray<SnapshotDirectory> Directories { get; }

    public IReadOnlyDictionary<string, ServerDefinition> ServerDefinitions => servers;

    public bool TryGetServerDefinition(string? hostname, out ServerDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(hostname))
        {
            definition = null!;
            return false;
        }

        return servers.TryGetValue(hostname, out definition!);
    }
}

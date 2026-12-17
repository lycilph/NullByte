using NullByte.Core.GameRuntime.Queries;

namespace NullByte.Core.Files;

/// <summary>Lists one discovered server directory through the actor-controlled editor boundary.</summary>
public sealed record EditorDirectoryCommand(Guid TargetServerId, string Directory)
    : ICommand<DirectoryListingView>;

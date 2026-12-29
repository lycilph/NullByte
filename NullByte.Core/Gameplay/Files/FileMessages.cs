using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Files;

public sealed record ChangeDirectoryCommand(string Path) : ICommand<string>;

public sealed record WriteFileCommand(string Path, string Content) : ICommand<string>;

public sealed record MakeDirectoryCommand(string Path) : ICommand<string>;

public sealed record DeletePathCommand(string Path, bool Recursive = false) : ICommand<string>;

public sealed record MovePathCommand(string Source, string Destination) : ICommand<string>;

public sealed record CopyFileCommand(string Source, string Destination) : ICommand<string>;

public sealed record RemoveDirectoryCommand(string Path) : ICommand<string>;

public sealed record CopyToServerCommand(ImmutableArray<string> Paths, string Hostname) : ICommand<ImmutableArray<string>>;

public sealed record ReadFileCommand(string Path) : ICommand<FileContentResult>;

public sealed record GetDirectoryListingQuery(string Hostname, string Directory) : IQuery<DirectoryListingQueryResult?>;

public sealed record GetFileContentQuery(string Hostname, string Path) : IQuery<FileContentQueryResult?>;

public sealed record WriteServerFileCommand(ServerId ServerId, string Path, string Content) : ICommand<string>;

public sealed record SaveServerFileCommand(
    ServerId ServerId,
    string Path,
    string Content,
    FileRevision? ExpectedRevision = null,
    bool CreateParents = true) : ICommand<FileWriteResult>;

public sealed record DeleteServerFileCommand(ServerId ServerId, string Path) : ICommand<string>;

public sealed record MoveServerFileCommand(ServerId ServerId, string Path, string DestinationPath) : ICommand<string>;

public sealed record CopyServerFilesCommand(
    ServerId SourceServerId,
    ServerId DestinationServerId,
    ImmutableArray<string> Paths) : ICommand<ImmutableArray<string>>;

public sealed record GetServerFilesQuery(ServerId ServerId) : IQuery<ServerFilesQueryResult?>;

public sealed record GetServerFileContentQuery(ServerId ServerId, string Path) : IQuery<ServerFileContentQueryResult?>;

public sealed record FileContentResult(
    string Hostname,
    string Path,
    string Content);

public sealed record WorkingDirectoryChanged(string Hostname, string Directory) : GameEvent;

public sealed record FileCreated(string Hostname, string Path, bool IsDirectory) : GameEvent;

public sealed record FileModified(string Hostname, string Path) : GameEvent;

public sealed record FileDeleted(string Hostname, string Path, bool IsDirectory) : GameEvent;

public sealed record FileRead(string Hostname, string Path) : GameEvent;

using NullByte.Core.Contracts;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Files;

public sealed record ChangeDirectoryCommand(string Path) : ICommand<string>;

public sealed record WriteFileCommand(string Path, string Content) : ICommand<string>;

public sealed record MakeDirectoryCommand(string Path) : ICommand<string>;

public sealed record DeletePathCommand(string Path, bool Recursive = false) : ICommand<string>;

public sealed record ReadFileCommand(string Path) : ICommand<FileContentResult>;

public sealed record GetDirectoryListingQuery(string Hostname, string Directory) : IQuery<DirectoryListingQueryResult?>;

public sealed record GetFileContentQuery(string Hostname, string Path) : IQuery<FileContentQueryResult?>;

public sealed record FileContentResult(
    string Hostname,
    string Path,
    string Content);

public sealed record WorkingDirectoryChanged(string Hostname, string Directory) : GameEvent;

public sealed record FileCreated(string Hostname, string Path, bool IsDirectory) : GameEvent;

public sealed record FileModified(string Hostname, string Path) : GameEvent;

public sealed record FileDeleted(string Hostname, string Path, bool IsDirectory) : GameEvent;

public sealed record FileRead(string Hostname, string Path) : GameEvent;

using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Files;

public sealed record DirectoryEntryQueryResult(string Name, bool IsDirectory);

public sealed record DirectoryListingQueryResult(
    string Hostname,
    string Directory,
    ImmutableArray<DirectoryEntryQueryResult> Entries);

public sealed record FileContentQueryResult(
    string Hostname,
    string Path,
    string Content);

public sealed record ServerFilesQueryResult(
    ServerId ServerId,
    string Hostname,
    ImmutableArray<string> Files);

public sealed record ServerFileContentQueryResult(
    ServerId ServerId,
    string Hostname,
    string Path,
    string Content);

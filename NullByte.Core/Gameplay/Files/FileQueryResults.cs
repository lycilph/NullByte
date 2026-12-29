using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Files;

public sealed record DirectoryEntryQueryResult(string Name, bool IsDirectory);

public sealed record DirectoryListingQueryResult(
    string Hostname,
    string Directory,
    ImmutableArray<DirectoryEntryQueryResult> Entries);

/// <summary>Opaque runtime-only token identifying one revision of one virtual file.</summary>
public readonly record struct FileRevision(long Value)
{
    public bool IsValid => Value > 0;
}

public sealed record FileContentQueryResult(
    string Hostname,
    string Path,
    string Content)
{
    public FileRevision Revision { get; init; }

    public DateTimeOffset ModifiedAt { get; init; }
}

public sealed record FileWriteResult(
    ServerId ServerId,
    string Hostname,
    string Path,
    FileRevision Revision,
    DateTimeOffset ModifiedAt);

public sealed record ServerFilesQueryResult(
    ServerId ServerId,
    string Hostname,
    ImmutableArray<string> Files);

public sealed record ServerFileContentQueryResult(
    ServerId ServerId,
    string Hostname,
    string Path,
    string Content)
{
    public FileRevision Revision { get; init; }

    public DateTimeOffset ModifiedAt { get; init; }
}

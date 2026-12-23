using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record DirectoryEntryView(string Name, bool IsDirectory);

public sealed record DirectoryListingView(
    string Hostname,
    string Directory,
    ImmutableArray<DirectoryEntryView> Entries);

public sealed record FileContentView(
    string Hostname,
    string Path,
    string Content);

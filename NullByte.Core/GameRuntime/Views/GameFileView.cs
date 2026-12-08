namespace NullByte.Core.GameRuntime.Views;

/// <summary>Immutable virtual file or directory exposed through a published game snapshot.</summary>
public sealed record GameFileView(string ServerId, string Path, bool IsDirectory, string? Content = null,
    DateTimeOffset Created = default, DateTimeOffset Modified = default);

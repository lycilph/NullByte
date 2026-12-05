using NullByte.Content.Network;
using NullByte.Content.Progression;

namespace NullByte.Infrastructure.Content;

/// <summary>
/// A complete, validated authored content set. No partially loaded result is exposed.
/// </summary>
public sealed record LoadedGameContent(
    string ContentId,
    string ContentVersion,
    NetworkContentDefinition Network,
    ProgressionContentDefinition Progression);

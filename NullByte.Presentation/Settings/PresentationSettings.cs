
using NullByte.Presentation.Application.Interface;

namespace NullByte.Presentation.Settings;

public sealed record PresentationSettings
{
    public string Interface { get; init; } = InterfaceKinds.Classic;

    public bool AutosaveEnabled { get; init; } = true;

    public bool SaveOnCloseAndLoadOnStart { get; init; } = true;

    public bool SkipStartupAnimation { get; init; }
}

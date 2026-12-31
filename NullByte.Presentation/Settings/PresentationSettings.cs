
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Application.Theme;

namespace NullByte.Presentation.Settings;

public sealed record PresentationSettings
{
    public string Interface { get; init; } = InterfaceKinds.Classic;

    public string Theme { get; init; } = ThemeKinds.Dark;

    public bool AutosaveEnabled { get; init; } = true;

    public bool SaveOnCloseAndLoadOnStart { get; init; } = true;

    public bool SkipStartupAnimation { get; init; }
}

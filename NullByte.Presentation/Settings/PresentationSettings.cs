namespace NullByte.Presentation.Settings;

public sealed record PresentationSettings
{
    public string Interface { get; init; } = InterfaceKinds.Classic;
}

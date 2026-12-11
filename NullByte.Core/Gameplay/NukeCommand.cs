namespace NullByte.Core.Gameplay;

public sealed record NukeCommand(string Hostname) : ICommand<NukeResult>;

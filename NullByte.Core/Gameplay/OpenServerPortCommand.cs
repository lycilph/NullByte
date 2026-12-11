using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay;

public sealed record OpenServerPortCommand(string Hostname, ServerPort Port) : ICommand<PortOpeningResult>;

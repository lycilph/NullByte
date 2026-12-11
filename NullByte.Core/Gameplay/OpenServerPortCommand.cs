using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay;

public sealed record OpenServerPortCommand(ServerPort Port) : ICommand<PortOpeningResult>;

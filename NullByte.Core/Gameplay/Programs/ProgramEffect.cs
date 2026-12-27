using NullByte.Core.Gameplay.Network;

namespace NullByte.Core.Gameplay.Programs;

public abstract record ProgramEffect;

public sealed record OpenServerPortEffect(ServerPort Port) : ProgramEffect;

public sealed record GrantUnlockEffect(string UnlockId) : ProgramEffect;

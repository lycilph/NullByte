using NullByte.Core.Persistence;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private GameSnapshot Handle(GetSaveSnapshotQuery query) => state.CaptureSnapshot(elapsedTime);
}

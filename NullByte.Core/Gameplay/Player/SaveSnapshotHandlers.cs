using NullByte.Core.Persistence;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Player;

internal static class SaveSnapshotHandlers
{
    public static GameSnapshot Handle(GetSaveSnapshotQuery query, IGameQueryContext context) =>
        context.CaptureSnapshot();
}

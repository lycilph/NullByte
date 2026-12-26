using NullByte.Core.Persistence;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Player;

internal static class SaveSnapshotFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterQuery<GetSaveSnapshotQuery, GameSnapshot>(
            new DelegateQueryHandler<GetSaveSnapshotQuery, GameSnapshot>(SaveSnapshotHandlers.Handle));
    }
}

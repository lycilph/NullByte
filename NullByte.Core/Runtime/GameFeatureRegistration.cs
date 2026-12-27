using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Scripting;

namespace NullByte.Core.Runtime;

internal static class GameFeatureRegistration
{
    public static void RegisterAll(GameHandlerRegistry registry)
    {
        PlayerFeatureRegistration.Register(registry);
        NetworkFeatureRegistration.Register(registry);
        CloudServerFeatureRegistration.Register(registry);
        FileFeatureRegistration.Register(registry);
        OperationsFeatureRegistration.Register(registry);
        ActivitiesFeatureRegistration.Register(registry);
        CompanyFeatureRegistration.Register(registry);
        FactionFeatureRegistration.Register(registry);
        AugmentationFeatureRegistration.Register(registry);
        HardwareFeatureRegistration.Register(registry);
        ProgramFeatureRegistration.Register(registry);
        BotnetFeatureRegistration.Register(registry);
        ChronicleFeatureRegistration.Register(registry);
        EventRuleFeatureRegistration.Register(registry);
        ScriptFeatureRegistration.Register(registry);
        SaveSnapshotFeatureRegistration.Register(registry);
    }
}

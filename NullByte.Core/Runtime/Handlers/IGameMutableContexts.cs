using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Skills;

namespace NullByte.Core.Runtime;

internal interface IGameMutableContext : IGameReadContext
{
    PlayerState Player { get; }

    NetworkState Network { get; }

    FileSystemState Files { get; }

    OperationsState Operations { get; }

    ActivityState Activities { get; }

    CompanyState Companies { get; }

    FactionState Factions { get; }

    AugmentationState Augmentations { get; }

    HardwareState Hardware { get; }

    ProgramState Programs { get; }

    BotnetState Botnet { get; }

    ChronicleState Chronicle { get; }

    DeterministicRandom Random { get; }

    void Emit(GameEvent gameEvent);

    void SetSpeed(double speed);

    void SetPaused(bool paused);

    bool IsCapabilityAvailable(string unlockId);

    int GetSkillLevel(string skillId) =>
        SkillFormulas.CalculateLevel(skillId, Player.GetExperience(skillId), Balance, GetAugmentationModifiers());

    int GetHackingLevel() => GetSkillLevel(SkillIds.Hacking);

    AugmentationModifiers GetAugmentationModifiers() =>
        AugmentationModifiers.Calculate(Content, Augmentations);
}

internal interface IGameCommandContext : IGameMutableContext
{
    PrestigeResetResult Prestige();
}

internal interface IGameUpdateContext : IGameMutableContext
{
    TimeSpan FixedStep { get; }
}

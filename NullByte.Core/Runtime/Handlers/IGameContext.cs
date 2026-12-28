using NullByte.Core.Content;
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
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;

namespace NullByte.Core.Runtime;

internal interface IGameContext
{
    GameSetup Setup { get; }

    GameClock Clock { get; }

    GameMode Mode { get; }

    GameContent Content => Setup.Content;

    BalanceConfig Balance => Setup.Balance;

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

    ScriptState Scripts { get; }

    DeterministicRandom Random { get; }

    TimeSpan FixedStep { get; }

    void Emit(GameEvent gameEvent);

    PrestigeResetResult Prestige();

    void SetSpeed(double speed);

    void SetPaused(bool paused);

    bool IsCapabilityAvailable(string unlockId);

    GameSnapshot CaptureSnapshot();

    int GetSkillLevel(string skillId) =>
        SkillFormulas.CalculateLevel(skillId, Player.GetExperience(skillId), Balance, GetAugmentationModifiers());

    int GetHackingLevel() => GetSkillLevel(SkillIds.Hacking);

    AugmentationModifiers GetAugmentationModifiers() =>
        AugmentationModifiers.Calculate(Content, Augmentations);
}

using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;

namespace NullByte.Core.Runtime;

internal interface IGameQueryContext : IGameReadContext
{
    IPlayerStateView Player { get; }

    INetworkStateView Network { get; }

    IFileSystemStateView Files { get; }

    ICompanyStateView Companies { get; }

    IFactionStateView Factions { get; }

    IAugmentationStateView Augmentations { get; }

    IHardwareStateView Hardware { get; }

    IProgramStateView Programs { get; }

    IBotnetStateView Botnet { get; }

    IChronicleStateView Chronicle { get; }

    GameSnapshot CaptureSnapshot();

    int GetSkillLevel(string skillId) =>
        SkillFormulas.CalculateLevel(skillId, Player.GetExperience(skillId), Balance, GetAugmentationModifiers());

    int GetHackingLevel() => GetSkillLevel(SkillIds.Hacking);

    AugmentationModifiers GetAugmentationModifiers() =>
        AugmentationModifiers.Calculate(Content, Augmentations);
}

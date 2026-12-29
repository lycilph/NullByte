using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Scripting;

namespace NullByte.Core.Gameplay.Chronicle;

internal static class CapabilityGate
{
    public static string? RequiredUnlock(object command) => command switch
    {
        RecordStatusInspectedCommand => UnlockIds.PlayerInspect,
        ScanCommand => UnlockIds.NetworkScan,
        AnalyzeCommand => UnlockIds.NetworkAnalyze,
        ConnectCommand or HomeCommand => UnlockIds.NetworkConnect,
        NukeCommand or OpenServerPortCommand => UnlockIds.ServerRootAccess,
        BackdoorCommand => UnlockIds.ServerBackdoor,
        HackCommand or GrowCommand or WeakenCommand => UnlockIds.ServerOperations,
        PurchaseProgramCommand => UnlockIds.HostControls,
        ChangeDirectoryCommand => UnlockIds.FilesNavigation,
        ReadFileCommand => UnlockIds.FilesRead,
        WriteFileCommand or MakeDirectoryCommand or DeletePathCommand or RemoveDirectoryCommand or
            MovePathCommand or CopyFileCommand or CopyToServerCommand => UnlockIds.FilesManage,
        WriteServerFileCommand or SaveServerFileCommand or DeleteServerFileCommand or MoveServerFileCommand or
            CopyServerFilesCommand => UnlockIds.FilesManage,
        StartStudyCommand or StartTrainingCommand => UnlockIds.ActivitiesLearn,
        StartCrimeCommand => UnlockIds.ActivitiesCrime,
        ApplyForCompanyCommand or StartCompanyWorkCommand => UnlockIds.ActivitiesWork,
        StopActivityCommand or SetActivityModeCommand => UnlockIds.ActivitiesManage,
        JoinFactionCommand or StartFactionWorkCommand => UnlockIds.FactionsManage,
        PurchaseAugmentationCommand => UnlockIds.AugmentationsPurchase,
        InstallAugmentationsCommand => UnlockIds.PrestigeInstall,
        PurchaseBotnetNodeCommand => UnlockIds.BotnetPurchase,
        UpgradeBotnetNodeCommand => UnlockIds.BotnetUpgrade,
        PurchaseCloudServerCommand => UnlockIds.CloudPurchase,
        UpgradeCloudServerCommand or RenameCloudServerCommand => UnlockIds.CloudManage,
        CompleteDialogueEntryCommand => UnlockIds.SystemDialog,
        PurchaseHardwareCommand => UnlockIds.HardwareCommand,
        StartScriptProcessCommand => UnlockIds.ScriptsExecute,
        KillScriptProcessCommand or KillAllScriptProcessesCommand => UnlockIds.ScriptsControl,
        RecordScriptStartedCommand => null,
        _ => null
    };

    public static CommandResult<TResult> UnlockRequired<TResult>(string unlockId) =>
        CommandResult<TResult>.Rejected(
            "unlock-required",
            $"This action requires the '{unlockId}' capability, which is not available yet.");
}

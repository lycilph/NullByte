using NullByte.Core.Scripting;
using NullByte.Core.Files;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.Narrative;
using NullByte.Domain;
using NullByte.Domain.Activities;

namespace NullByte.Core.GameRuntime.Commands;

/// <summary>Applies progression capability requirements to player-initiated gameplay commands.</summary>
public sealed class CapabilityActorPolicy(IActorPolicy inner, CapabilityAvailability availability) : IActorPolicy
{
    public ActorPolicyDecision Evaluate(Actor actor, ICommand command, GameState state)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);

        var existing = inner.Evaluate(actor, command, state);
        if (!existing.IsAllowed || actor.Kind == ActorKind.System)
            return existing;

        var capability = GetRequiredCapability(command);
        if (capability is null)
            return ActorPolicyDecision.Allow();

        if (!availability.IsDefined(capability))
        {
            return ActorPolicyDecision.Reject(
                "capability-not-defined",
                $"This action requires the '{capability}' capability, but that capability is not defined.");
        }

        if (availability.IsAvailable(state, capability))
            return ActorPolicyDecision.Allow();

        return ActorPolicyDecision.Reject(
            "capability-not-available",
            $"This action requires the '{capability}' capability, which is not available yet.");
    }

    private static string? GetRequiredCapability(ICommand command) => command switch
    {
        StatusInspectedCommand => "player.inspect",
        ScanCommand => "network.scan",
        AnalyzeCommand => "network.analyze",
        ConnectCommand or HomeCommand => "network.connect",
        NukeCommand or OpenServerPortCommand => "server.root-access",
        BackdoorCommand => "server.backdoor",
        HackCommand or GrowCommand or WeakenCommand => "server.operations",
        PurchaseProgramCommand => "host.controls",
        FileOperationCommand file => file.Operation switch
        {
            FileOperationKind.List or FileOperationKind.ChangeDirectory or FileOperationKind.PrintWorkingDirectory => "files.navigation",
            FileOperationKind.Read => "files.read",
            _ => "files.manage"
        },
        ServerFileCommand file => file.Operation switch
        {
            ServerFileOperationKind.List => "files.navigation",
            ServerFileOperationKind.Read => "files.read",
            _ => "files.manage"
        },
        EditorDirectoryCommand => "files.navigation",
        EditorFileCommand file => file.Operation switch
        {
            EditorFileOperation.Read => "files.read",
            EditorFileOperation.Write => "files.manage",
            _ => "files.manage"
        },
        EditorFileSystemCommand => "files.manage",
        IntegrationScriptRunCommand => "scripts.execute",
        PurchaseBotnetNodeCommand => "botnet.purchase",
        UpgradeBotnetNodeCommand => "botnet.upgrade",
        PurchaseCloudServerCommand => "cloud.purchase",
        UpgradeCloudServerCommand or RenameCloudServerCommand => "cloud.manage",
        StartActivityCommand activity => activity.Kind switch
        {
            ActivityArea.Study or ActivityArea.Training => "activities.learn",
            ActivityArea.Work => "activities.work",
            ActivityArea.Crime => "activities.crime",
            _ => "activities.manage"
        },
        StopActivityCommand or SetActivityModeCommand => "activities.manage",
        EvaluateFactionInvitationsCommand => "factions.inspect",
        JoinFactionCommand or StartFactionWorkCommand => "factions.manage",
        PurchaseAugmentationCommand => "augmentations.purchase",
        CompleteDialogueEntryCommand => "system.dialog",
        _ => null
    };
}

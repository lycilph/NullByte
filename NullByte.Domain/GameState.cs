using NullByte.Domain.Activities;
using NullByte.Domain.Botnets;
using NullByte.Domain.Files;
using NullByte.Domain.Networking;
using NullByte.Domain.Narrative;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Domain;

public sealed class GameState
{
    public GameState(Player player, Network network, DateTimeOffset createdAt, VirtualFileSystem? fileSystem = null, Botnet? botnet = null, ActivityState? activities = null, EmploymentState? employment = null, FactionState? factions = null, AugmentationState? augmentations = null, GameProgressionState? progression = null, DialogueHistoryState? dialogueHistory = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(network);

        Player = player;
        Network = network;
        CreatedAt = createdAt;
        FileSystem = fileSystem ?? new VirtualFileSystem();
        Botnet = botnet ?? new Botnet();
        Activities = activities ?? new ActivityState();
        Employment = employment ?? new EmploymentState();
        Factions = factions ?? new FactionState();
        Augmentations = augmentations ?? new AugmentationState();
        Progression = progression ?? new GameProgressionState();
        DialogueHistory = dialogueHistory ?? new DialogueHistoryState();
        FileSystem.Changed += OnFileSystemChanged;
    }

    public Player Player { get; }
    public Network Network { get; }
    public DateTimeOffset CreatedAt { get; }
    public VirtualFileSystem FileSystem { get; }
    public Botnet Botnet { get; }
    public ActivityState Activities { get; }
    public EmploymentState Employment { get; }
    public FactionState Factions { get; }
    public AugmentationState Augmentations { get; }
    public GameProgressionState Progression { get; }
    public DialogueHistoryState DialogueHistory { get; }

    private void OnFileSystemChanged(FileChange change)
    {
        if (Player.CurrentServerId != change.ServerId || Player.CurrentDirectory.Length == 0) return;
        var current = Player.CurrentDirectory;
        if (change.IsDirectory && (current == change.Path || current.StartsWith(change.Path + "/", StringComparison.Ordinal)))
            Player.ResetDirectory();
    }
}

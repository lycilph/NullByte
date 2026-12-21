using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Persistence;

public sealed record SnapshotClock(TimeSpan Elapsed, double Speed, bool IsPaused);

public sealed record SnapshotPlayer(
    decimal Money,
    double HackingExperience,
    string HomeServer,
    string CurrentServer,
    string CurrentDirectory,
    ImmutableArray<string> DiscoveredServers);

public sealed record SnapshotServer(string Hostname, decimal Money, double Security);

public sealed record SnapshotFile(string Hostname, string Path, string Content);

public sealed record SnapshotDirectory(string Hostname, string Path);

public sealed record SnapshotNarrativeEntry(
    long Id,
    string DefinitionId,
    string Text,
    ProgressionScope Scope,
    bool Seen);

public sealed record SnapshotActivity(
    ActivityKind Kind,
    string CourseId,
    string FacilityId,
    ActivityMode Mode,
    TimeSpan Elapsed,
    decimal MoneySpent,
    double HackingExperienceGained,
    string FactionId = "",
    FactionWorkKind WorkKind = FactionWorkKind.Hacking,
    double FactionReputationGained = 0d);

public sealed record SnapshotFaction(
    string Id,
    bool IsInvited,
    bool IsJoined,
    double Reputation,
    double Favor);

public sealed record SnapshotFactions(ImmutableArray<SnapshotFaction> Factions);

public sealed record SnapshotInstalledAugmentation(string Id, int Level);

public sealed record SnapshotAugmentations(
    ImmutableArray<SnapshotInstalledAugmentation> Installed,
    ImmutableArray<string> Queued,
    int InstallCount);

public sealed record SnapshotHardware(
    ImmutableArray<string> PermanentOwned,
    ImmutableArray<string> RunOwned);

public sealed record SnapshotProgression(
    ImmutableArray<string> PermanentCompletedRules,
    ImmutableArray<string> RunCompletedRules,
    ImmutableArray<string> PermanentUnlocks,
    ImmutableArray<string> RunUnlocks,
    long NextEntryId,
    ImmutableArray<SnapshotNarrativeEntry> Entries);

/// <summary>
/// Immutable, versioned save state captured on the game loop and restored into a fresh runtime.
/// </summary>
public sealed record GameSnapshot
{
    public const int CurrentVersion = 5;

    // Defaults are intentionally invalid so deserialized JSON that omits required sections
    // fails shape validation instead of silently restoring fabricated state.
    public int Version { get; init; }

    public SnapshotClock Clock { get; init; } = null!;

    public ulong RandomState { get; init; }

    public SnapshotPlayer Player { get; init; } = null!;

    public ImmutableArray<SnapshotServer> Servers { get; init; } = [];

    public ImmutableArray<SnapshotFile> Files { get; init; } = [];

    public ImmutableArray<SnapshotDirectory> Directories { get; init; } = [];

    public SnapshotActivity? Activity { get; init; }

    public SnapshotFactions Factions { get; init; } = null!;

    public SnapshotAugmentations Augmentations { get; init; } = null!;

    public SnapshotHardware Hardware { get; init; } = null!;

    public SnapshotProgression Progression { get; init; } = null!;

    internal void Validate(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        if (Version != CurrentVersion)
            throw new NotSupportedException($"Save version {Version} is not supported.");

        ValidateClock(Clock);
        ValidateServers(setup);
        ValidateFiles(setup);
        ValidatePlayer(setup);
        ValidateActivity(Activity, setup.Content);
        ValidateProgression(Progression);
        ValidateFactions(Factions, setup.Content);
        ValidateAugmentations(Augmentations, setup.Content);
        ValidateHardware(Hardware, setup.Content);
    }

    private static void ValidateClock(SnapshotClock? clock)
    {
        if (clock is null)
            throw new ArgumentException("Save snapshot is missing clock state.");
        if (clock.Elapsed < TimeSpan.Zero)
            throw new ArgumentException("Saved elapsed time cannot be negative.");
        if (!double.IsFinite(clock.Speed) || clock.Speed < 0.1 || clock.Speed > 100)
            throw new ArgumentException("Saved simulation speed must be between 0.1 and 100.");
    }

    private void ValidateServers(GameSetup setup)
    {
        if (Servers.IsDefault)
            throw new ArgumentException("Save snapshot is missing server state.");

        var definitions = setup.Servers.ToDictionary(
            server => server.Hostname,
            StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var server in Servers)
        {
            if (server is null)
                throw new ArgumentException("Save snapshot contains a null server entry.");
            if (!TryGetDefinition(definitions, server.Hostname, out var definition))
                throw new ArgumentException($"Save snapshot references unknown server '{server.Hostname}'.");
            if (!seen.Add(server.Hostname))
                throw new ArgumentException($"Save snapshot contains duplicate server '{server.Hostname}'.");
            if (server.Money < 0m || server.Money > definition.MaximumMoney)
                throw new ArgumentException($"Saved money for server '{server.Hostname}' is out of range.");
            if (!double.IsFinite(server.Security) ||
                server.Security < definition.MinimumSecurity ||
                server.Security > 100d)
            {
                throw new ArgumentException($"Saved security for server '{server.Hostname}' is out of range.");
            }
        }

        if (seen.Count != definitions.Count)
            throw new ArgumentException("Save snapshot is missing state for one or more servers.");
    }

    private void ValidateFiles(GameSetup setup)
    {
        if (Files.IsDefault)
            throw new ArgumentException("Save snapshot is missing file state.");
        if (Directories.IsDefault)
            throw new ArgumentException("Save snapshot is missing directory state.");

        var definitions = setup.Servers.ToDictionary(
            server => server.Hostname,
            StringComparer.OrdinalIgnoreCase);
        var directoryKeys = new HashSet<string>(StringComparer.Ordinal);
        var fileKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var directory in Directories)
        {
            if (directory is null)
                throw new ArgumentException("Save snapshot contains a null directory entry.");
            if (!TryGetDefinition(definitions, directory.Hostname, out _))
                throw new ArgumentException($"Save snapshot directory references unknown server '{directory.Hostname}'.");
            if (string.IsNullOrEmpty(directory.Path) ||
                !VirtualPath.TryNormalizeDirectory(directory.Path, out var normalized, out _) ||
                !string.Equals(normalized, directory.Path, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Save snapshot contains invalid directory path '{directory.Path}'.");
            }
            if (!directoryKeys.Add(Key(directory.Hostname, directory.Path)))
                throw new ArgumentException($"Save snapshot contains duplicate directory '{directory.Hostname}:{directory.Path}'.");
        }

        foreach (var file in Files)
        {
            if (file is null)
                throw new ArgumentException("Save snapshot contains a null file entry.");
            if (!TryGetDefinition(definitions, file.Hostname, out _))
                throw new ArgumentException($"Save snapshot file references unknown server '{file.Hostname}'.");
            if (file.Path is null ||
                !VirtualPath.TryNormalizeFile(file.Path, out var normalized, out _) ||
                !string.Equals(normalized, file.Path, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Save snapshot contains invalid file path '{file.Path}'.");
            }
            if (file.Content is null)
                throw new ArgumentException($"Save snapshot file '{file.Hostname}:{file.Path}' is missing content.");
            var key = Key(file.Hostname, file.Path);
            if (!fileKeys.Add(key))
                throw new ArgumentException($"Save snapshot contains duplicate file '{file.Hostname}:{file.Path}'.");
            if (directoryKeys.Contains(key))
                throw new ArgumentException($"Save snapshot uses '{file.Hostname}:{file.Path}' as both a file and a directory.");
        }

        foreach (var file in Files)
        {
            var prefix = Key(file.Hostname, file.Path) + "/";
            if (directoryKeys.Any(key => key.StartsWith(prefix, StringComparison.Ordinal)) ||
                fileKeys.Any(key => key.StartsWith(prefix, StringComparison.Ordinal)))
            {
                throw new ArgumentException(
                    $"Save snapshot file '{file.Hostname}:{file.Path}' conflicts with a descendant path.");
            }
        }
    }

    private void ValidatePlayer(GameSetup setup)
    {
        var player = Player;
        if (player is null)
            throw new ArgumentException("Save snapshot is missing player state.");

        var definitions = setup.Servers.ToDictionary(
            server => server.Hostname,
            StringComparer.OrdinalIgnoreCase);
        if (player.Money < 0m)
            throw new ArgumentException("Saved player money cannot be negative.");
        if (!double.IsFinite(player.HackingExperience) || player.HackingExperience < 0d)
            throw new ArgumentException("Saved hacking experience must be finite and non-negative.");
        if (!TryGetDefinition(definitions, player.HomeServer, out _) ||
            !string.Equals(player.HomeServer, setup.HomeHostname, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"Saved home server '{player.HomeServer}' does not match the game setup.");
        }
        if (!TryGetDefinition(definitions, player.CurrentServer, out _))
            throw new ArgumentException($"Saved current server '{player.CurrentServer}' does not exist.");
        if (player.CurrentDirectory is null ||
            !VirtualPath.TryNormalizeDirectory(player.CurrentDirectory, out var directory, out _) ||
            !string.Equals(directory, player.CurrentDirectory, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Saved current directory '{player.CurrentDirectory}' is invalid.");
        }
        if (player.DiscoveredServers.IsDefault)
            throw new ArgumentException("Save snapshot is missing discovered servers.");

        var discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hostname in player.DiscoveredServers)
        {
            if (!TryGetDefinition(definitions, hostname, out _))
                throw new ArgumentException($"Save snapshot discovered unknown server '{hostname}'.");
            if (!discovered.Add(hostname))
                throw new ArgumentException($"Save snapshot contains duplicate discovered server '{hostname}'.");
        }
        if (!discovered.Contains(player.HomeServer))
            throw new ArgumentException("Saved discovered servers must include the home server.");
        if (!discovered.Contains(player.CurrentServer))
            throw new ArgumentException("Saved discovered servers must include the current server.");

        if (player.CurrentDirectory.Length > 0 &&
            !Directories.Any(entry =>
                string.Equals(entry.Hostname, player.CurrentServer, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(entry.Path, player.CurrentDirectory, StringComparison.Ordinal)))
        {
            throw new ArgumentException("Saved current directory does not exist on the current server.");
        }
    }

    private static void ValidateActivity(SnapshotActivity? activity, Content.GameContent content)
    {
        if (activity is null)
            return;
        if (!Enum.IsDefined(activity.Kind))
            throw new ArgumentException("Saved activity kind is invalid.");
        if (!Enum.IsDefined(activity.Mode))
            throw new ArgumentException("Saved activity mode is invalid.");
        if (activity.Elapsed < TimeSpan.Zero)
            throw new ArgumentException("Saved activity elapsed time cannot be negative.");
        if (activity.MoneySpent < 0m)
            throw new ArgumentException("Saved activity money spent cannot be negative.");
        if (!double.IsFinite(activity.HackingExperienceGained) || activity.HackingExperienceGained < 0d)
            throw new ArgumentException("Saved activity experience gained must be finite and non-negative.");
        if (!double.IsFinite(activity.FactionReputationGained) || activity.FactionReputationGained < 0d)
            throw new ArgumentException("Saved activity faction reputation gained must be finite and non-negative.");

        if (activity.Kind == ActivityKind.FactionWork)
        {
            if (string.IsNullOrWhiteSpace(activity.FactionId))
                throw new ArgumentException("Saved faction work requires a faction ID.");
            var faction = content.FindFaction(activity.FactionId);
            if (faction is null)
                throw new ArgumentException($"Saved activity references unknown faction '{activity.FactionId}'.");
            if (!Enum.IsDefined(activity.WorkKind) ||
                (faction.WorkKinds.IsDefaultOrEmpty is false && !faction.WorkKinds.Contains(activity.WorkKind)))
            {
                throw new ArgumentException(
                    $"Saved activity work kind '{activity.WorkKind}' is not offered by faction '{faction.Id}'.");
            }
            return;
        }

        if (string.IsNullOrWhiteSpace(activity.CourseId) || string.IsNullOrWhiteSpace(activity.FacilityId))
            throw new ArgumentException("Saved activity requires course and facility IDs.");
        var course = content.FindStudyCourse(activity.CourseId);
        if (course is null)
            throw new ArgumentException($"Saved activity references unknown course '{activity.CourseId}'.");
        var facility = content.FindStudyFacility(activity.FacilityId);
        if (facility is null)
            throw new ArgumentException($"Saved activity references unknown facility '{activity.FacilityId}'.");
        if (!course.AllowedFacilityIds.IsDefaultOrEmpty &&
            !course.AllowedFacilityIds.Contains(facility.Id, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                $"Saved activity facility '{facility.Id}' is not allowed for course '{course.Id}'.");
        }
    }

    private static void ValidateFactions(SnapshotFactions? factions, GameContent content)
    {
        if (factions is null)
            throw new ArgumentException("Save snapshot is missing faction state.");
        if (factions.Factions.IsDefault)
            throw new ArgumentException("Save snapshot is missing faction state.");

        var definitions = content.Factions.ToDictionary(
            faction => faction.Id,
            StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var faction in factions.Factions)
        {
            if (faction is null)
                throw new ArgumentException("Save snapshot contains a null faction entry.");
            if (string.IsNullOrWhiteSpace(faction.Id))
                throw new ArgumentException("Save snapshot faction entries require an ID.");
            if (!definitions.TryGetValue(faction.Id, out var definition))
                throw new ArgumentException($"Save snapshot references unknown faction '{faction.Id}'.");
            if (!seen.Add(faction.Id))
                throw new ArgumentException($"Save snapshot contains duplicate faction '{faction.Id}'.");
            if (faction.IsInvited && faction.IsJoined)
                throw new ArgumentException($"Save snapshot faction '{faction.Id}' cannot be both invited and joined.");
            if (!double.IsFinite(faction.Reputation) || faction.Reputation < 0d)
                throw new ArgumentException($"Saved reputation for faction '{definition.Id}' must be finite and non-negative.");
            if (!double.IsFinite(faction.Favor) || faction.Favor < 0d)
                throw new ArgumentException($"Saved favor for faction '{definition.Id}' must be finite and non-negative.");
        }

        if (seen.Count != definitions.Count)
            throw new ArgumentException("Save snapshot is missing state for one or more factions.");
    }

    private static void ValidateAugmentations(SnapshotAugmentations? augmentations, GameContent content)
    {
        if (augmentations is null)
            throw new ArgumentException("Save snapshot is missing augmentation state.");
        if (augmentations.Installed.IsDefault || augmentations.Queued.IsDefault)
            throw new ArgumentException("Save snapshot is missing augmentation collections.");
        if (augmentations.InstallCount < 0)
            throw new ArgumentException("Save snapshot augmentation install count cannot be negative.");

        var definitions = content.Augmentations.ToDictionary(
            augmentation => augmentation.Id,
            StringComparer.OrdinalIgnoreCase);
        var installedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var installed in augmentations.Installed)
        {
            if (installed is null)
                throw new ArgumentException("Save snapshot contains a null installed augmentation.");
            if (string.IsNullOrWhiteSpace(installed.Id))
                throw new ArgumentException("Save snapshot installed augmentations require an ID.");
            if (!definitions.TryGetValue(installed.Id, out var definition))
                throw new ArgumentException($"Save snapshot references unknown augmentation '{installed.Id}'.");
            if (!installedIds.Add(installed.Id))
                throw new ArgumentException($"Save snapshot contains duplicate installed augmentation '{installed.Id}'.");
            if (installed.Level < 1)
                throw new ArgumentException($"Saved augmentation '{definition.Id}' level must be positive.");
            if (!definition.Repeatable && installed.Level != 1)
                throw new ArgumentException($"Saved non-repeatable augmentation '{definition.Id}' has an invalid level.");
        }

        var queuedCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var queuedId in augmentations.Queued)
        {
            if (string.IsNullOrWhiteSpace(queuedId))
                throw new ArgumentException("Save snapshot queued augmentations require an ID.");
            if (!definitions.TryGetValue(queuedId, out _))
                throw new ArgumentException($"Save snapshot references unknown queued augmentation '{queuedId}'.");
            queuedCounts[queuedId] = queuedCounts.GetValueOrDefault(queuedId) + 1;
        }

        foreach (var (id, definition) in definitions)
        {
            if (definition.Repeatable)
                continue;

            var installedLevel = augmentations.Installed
                .Where(entry => string.Equals(entry.Id, id, StringComparison.OrdinalIgnoreCase))
                .Sum(entry => entry.Level);
            if (installedLevel + queuedCounts.GetValueOrDefault(id) > 1)
                throw new ArgumentException($"Saved non-repeatable augmentation '{definition.Id}' is owned more than once.");
        }
    }

    private static void ValidateHardware(SnapshotHardware? hardware, GameContent content)
    {
        if (hardware is null)
            throw new ArgumentException("Save snapshot is missing hardware state.");
        if (hardware.PermanentOwned.IsDefault || hardware.RunOwned.IsDefault)
            throw new ArgumentException("Save snapshot is missing hardware ownership collections.");

        var definitions = content.Hardware.ToDictionary(
            definition => definition.Id,
            StringComparer.OrdinalIgnoreCase);

        ValidateHardwareScope(hardware.PermanentOwned, HardwareOwnershipScope.Permanent, definitions, "permanent");
        ValidateHardwareScope(hardware.RunOwned, HardwareOwnershipScope.Run, definitions, "run");
    }

    private static void ValidateHardwareScope(
        ImmutableArray<string> hardwareIds,
        HardwareOwnershipScope expectedScope,
        IReadOnlyDictionary<string, HardwareDefinition> definitions,
        string scopeName)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hardwareId in hardwareIds)
        {
            if (string.IsNullOrWhiteSpace(hardwareId))
                throw new ArgumentException($"Save snapshot contains an empty {scopeName} hardware ID.");
            if (!definitions.TryGetValue(hardwareId, out var definition))
                throw new ArgumentException($"Save snapshot references unknown hardware '{hardwareId}'.");
            if (definition.OwnershipScope != expectedScope)
            {
                throw new ArgumentException(
                    $"Save snapshot lists hardware '{hardwareId}' with the wrong ownership scope.");
            }
            if (!seen.Add(hardwareId))
                throw new ArgumentException($"Save snapshot contains duplicate {scopeName} hardware '{hardwareId}'.");
        }
    }

    private static void ValidateProgression(SnapshotProgression? progression)
    {
        if (progression is null)
            throw new ArgumentException("Save snapshot is missing progression state.");
        if (progression.PermanentCompletedRules.IsDefault ||
            progression.RunCompletedRules.IsDefault ||
            progression.PermanentUnlocks.IsDefault ||
            progression.RunUnlocks.IsDefault ||
            progression.Entries.IsDefault)
        {
            throw new ArgumentException("Save snapshot is missing progression collections.");
        }

        ValidateRuleIds(progression.PermanentCompletedRules, "permanent");
        ValidateRuleIds(progression.RunCompletedRules, "run");
        ValidateUnlockIds(progression.PermanentUnlocks, "permanent");
        ValidateUnlockIds(progression.RunUnlocks, "run");

        var entryIds = new HashSet<long>();
        long highestEntryId = 0;
        foreach (var entry in progression.Entries)
        {
            if (entry is null)
                throw new ArgumentException("Save snapshot contains a null narrative entry.");
            if (entry.Id <= 0 || !entryIds.Add(entry.Id))
                throw new ArgumentException($"Save snapshot contains invalid or duplicate narrative entry ID {entry.Id}.");
            if (string.IsNullOrWhiteSpace(entry.DefinitionId))
                throw new ArgumentException("Save snapshot narrative entries require a definition ID.");
            if (string.IsNullOrWhiteSpace(entry.Text))
                throw new ArgumentException("Save snapshot narrative entries require text.");
            if (!Enum.IsDefined(entry.Scope))
                throw new ArgumentException($"Save snapshot narrative entry {entry.Id} has an unknown scope.");
            highestEntryId = Math.Max(highestEntryId, entry.Id);
        }

        if (progression.NextEntryId < 1 || progression.NextEntryId <= highestEntryId)
            throw new ArgumentException("Save snapshot next narrative entry ID is invalid.");
    }

    private static void ValidateRuleIds(ImmutableArray<string> ruleIds, string scope)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ruleId in ruleIds)
        {
            if (string.IsNullOrWhiteSpace(ruleId))
                throw new ArgumentException($"Save snapshot contains an empty {scope} completed rule ID.");
            if (!seen.Add(ruleId))
                throw new ArgumentException($"Save snapshot contains duplicate {scope} completed rule '{ruleId}'.");
        }
    }

    private static void ValidateUnlockIds(ImmutableArray<string> unlockIds, string scope)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unlockId in unlockIds)
        {
            if (string.IsNullOrWhiteSpace(unlockId))
                throw new ArgumentException($"Save snapshot contains an empty {scope} unlock ID.");
            if (!seen.Add(unlockId))
                throw new ArgumentException($"Save snapshot contains duplicate {scope} unlock '{unlockId}'.");
        }
    }

    private static bool TryGetDefinition(
        IReadOnlyDictionary<string, ServerDefinition> definitions,
        string? hostname,
        out ServerDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(hostname))
        {
            definition = null!;
            return false;
        }

        return definitions.TryGetValue(hostname, out definition!);
    }

    private static string Key(string hostname, string path) =>
        hostname.ToLowerInvariant() + "\0" + path;
}

/// <summary>Requests an immutable save snapshot captured on the game loop.</summary>
public sealed record GetSaveSnapshotQuery : IQuery<GameSnapshot>;

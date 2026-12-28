namespace NullByte.ScriptApi;

/// <summary>
/// The API exposed to player-authored C# scripts through the global <c>nb</c> object.
/// Implementations are supplied by the scripting host and route gameplay calls
/// through the same Core command/query pipeline as the terminal and UI
/// (direct snapshot reads, print callbacks and the in-memory process table
/// are the only exceptions).
/// </summary>
/// <remarks>
/// A <c>hostname</c> argument of <c>""</c> (the default) targets the server
/// running the current script process; for ephemeral source runs without a
/// host server it targets the player's current server. An explicit hostname
/// must name a discovered server. Gameplay rejections surface as
/// <see cref="ScriptApiException"/> with a stable
/// <see cref="ScriptApiException.Code"/> — except the bool-style sub-API
/// results (botnet/cloud purchases, activity starts, crime outcomes), which
/// report failures in their result instead. Canceling the script or one of
/// its operations surfaces as <see cref="OperationCanceledException"/>.
/// </remarks>
public interface IScriptApi
{
    /// <summary>Arguments supplied when this script process was started (<c>nb.Args</c>).</summary>
    IReadOnlyList<string> Args { get; }

    /// <summary>Player information (<c>nb.Player</c>).</summary>
    IScriptPlayerApi Player { get; }

    /// <summary>Virtual file system access (<c>nb.Files</c>).</summary>
    IScriptFilesApi Files { get; }

    /// <summary>Botnet management (<c>nb.Botnet</c>).</summary>
    IScriptBotnetApi Botnet { get; }

    /// <summary>Cloud-server management (<c>nb.Cloud</c>).</summary>
    IScriptCloudApi Cloud { get; }

    /// <summary>Work, study, training and crime (<c>nb.Activities</c>).</summary>
    IScriptActivitiesApi Activities { get; }

    /// <summary>Faction information (<c>nb.Factions</c>).</summary>
    IScriptFactionsApi Factions { get; }

    /// <summary>Augmentation information (<c>nb.Augmentations</c>).</summary>
    IScriptAugmentationsApi Augmentations { get; }

    /// <summary>Server actions and information (<c>nb.Server</c>).</summary>
    IScriptServerApi Server { get; }

    /// <summary>Network discovery (<c>nb.Network</c>).</summary>
    IScriptNetworkApi Network { get; }

    /// <summary>Script process management (<c>nb.Process</c>).</summary>
    IScriptProcessApi Process { get; }

    /// <summary>
    /// Key/value storage local to this script process (<c>nb.Storage["target"] = "n00dles"</c>).
    /// Keys are case-sensitive. Values may be <c>null</c>, <see cref="string"/>, <see cref="bool"/>,
    /// integral numbers, finite floating-point numbers (<see cref="float"/>, <see cref="double"/> or
    /// <see cref="decimal"/>), and nested lists/dictionaries of those. A value reads back as the type
    /// it was stored as — <see cref="int"/> stays <see cref="int"/>, <see cref="long"/> stays
    /// <see cref="long"/>, <see cref="float"/>/<see cref="decimal"/> become <see cref="double"/> — so
    /// casts like <c>(int)nb.Storage["iteration"]</c> keep working after a reload. Smaller integral
    /// types (<see cref="byte"/>, <see cref="short"/>, …) read back as <see cref="int"/>. Other values, null or
    /// empty keys, and excessively deep or cyclic structures are rejected with
    /// <see cref="ScriptApiException"/>. The storage lives and dies with this process: it is saved
    /// with the process's launch record and restored when the process is restarted after a load, and
    /// it is discarded when the process finishes or is killed. Ephemeral source runs get a throwaway
    /// in-memory dictionary that is never persisted.
    /// </summary>
    [RamCost(0.1)]
    IDictionary<string, object?> Storage { get; }

    /// <summary>
    /// Writes a value to the output of this script run (its <c>ToString()</c>,
    /// or an empty line for null).
    /// </summary>
    [RamCost(0.1)]
    void Print(object? value);

    /// <summary>Waits for the given amount of game time (pause/speed aware, cancellable).</summary>
    [RamCost(0.1)]
    Task SleepAsync(TimeSpan duration);
}

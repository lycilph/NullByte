using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Persistence;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NullByte.Presentation.Persistence;

/// <summary>
/// Presentation adapter for versioned JSON save files. Serialization and file I/O happen
/// off the game loop; loading returns a validated replacement game without swapping it.
/// Save/load operations are serialized so automatic and manual writes cannot interleave
/// with a load-and-replace transaction.
/// </summary>
public sealed class SaveGameService : ISaveGameService
{
    public const string DefaultSlot = "default";
    public const string AutosaveSlot = "autosave";
    public const int MaxSlotLength = 32;

    private readonly string saveDirectory;
    private readonly Func<GameSnapshot, IGame> createGame;
    private readonly SemaphoreSlim operationGate = new(1, 1);
    private readonly JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase),
            new ServerIdJsonConverter(),
            new ActivityTargetJsonConverter(),
            new PersistedScriptValueJsonConverter()
        }
    };

    public SaveGameService(string saveDirectory, Func<GameSnapshot, IGame> createGame)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(saveDirectory);
        ArgumentNullException.ThrowIfNull(createGame);
        this.saveDirectory = saveDirectory;
        this.createGame = createGame;
    }

    public static bool IsValidSlotName(string? slot) =>
        !string.IsNullOrEmpty(slot) &&
        slot.Length <= MaxSlotLength &&
        slot.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    public static bool IsReservedSlotName(string? slot) =>
        string.Equals(slot, AutosaveSlot, StringComparison.OrdinalIgnoreCase);

    public async Task SaveAsync(IGame game, string slot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        ValidateSlot(slot);

        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var snapshot = await game.QueryAsync(new GetSaveSnapshotQuery(), cancellationToken).ConfigureAwait(false);
            var path = GetSlotPath(slot);
            var temporaryPath = Path.Combine(saveDirectory, $".{slot}.{Guid.NewGuid():N}.tmp");
            Directory.CreateDirectory(saveDirectory);
            try
            {
                await using (var stream = new FileStream(
                    temporaryPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 4096,
                    useAsync: true))
                {
                    await JsonSerializer.SerializeAsync(stream, snapshot, jsonOptions, cancellationToken).ConfigureAwait(false);
                }

                File.Move(temporaryPath, path, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
        }
        finally
        {
            operationGate.Release();
        }
    }

    public async Task<IGame> LoadAsync(string slot, CancellationToken cancellationToken = default)
    {
        ValidateSlot(slot);

        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await LoadCoreAsync(slot, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            operationGate.Release();
        }
    }

    public async Task LoadAndReplaceAsync(
        string slot,
        Func<IGame, Task> beforeReplace,
        Action<IGame> replace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(beforeReplace);
        ArgumentNullException.ThrowIfNull(replace);
        ValidateSlot(slot);

        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        IGame? replacement = null;
        try
        {
            replacement = await LoadCoreAsync(slot, cancellationToken).ConfigureAwait(false);
            await beforeReplace(replacement).ConfigureAwait(false);
            replace(replacement);
            replacement = null;
        }
        finally
        {
            if (replacement is IDisposable disposable)
                disposable.Dispose();
            operationGate.Release();
        }
    }

    public async Task NewGameAndReplaceAsync(
        GameMode mode,
        Func<GameMode, IGame> createGame,
        Func<IGame, Task> beforeReplace,
        Action<IGame> replace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(createGame);
        ArgumentNullException.ThrowIfNull(beforeReplace);
        ArgumentNullException.ThrowIfNull(replace);
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown progression mode.");

        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        IGame? replacement = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            replacement = createGame(mode);
            await beforeReplace(replacement).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            replace(replacement);
            replacement = null;
        }
        finally
        {
            if (replacement is IDisposable disposable)
                disposable.Dispose();
            operationGate.Release();
        }
    }

    public Task<IReadOnlyList<string>> ListSlotsAsync(CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<string>>(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Directory.Exists(saveDirectory))
                return [];

            var slots = new List<string>();
            try
            {
                foreach (var path in Directory.EnumerateFiles(saveDirectory))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var fileName = Path.GetFileName(path);
                    if (!fileName.EndsWith(".json", StringComparison.Ordinal))
                        continue;

                    var slot = fileName[..^".json".Length];
                    if (IsValidSlotName(slot))
                        slots.Add(slot);
                }
            }
            catch (DirectoryNotFoundException)
            {
                return [];
            }

            slots.Sort(StringComparer.OrdinalIgnoreCase);
            return slots;
        }, cancellationToken);

    private async Task<IGame> LoadCoreAsync(string slot, CancellationToken cancellationToken)
    {
        var path = GetSlotPath(slot);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Save slot '{slot}' was not found.", path);

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            useAsync: true);
        var snapshot = await JsonSerializer.DeserializeAsync<GameSnapshot>(
            stream,
            jsonOptions,
            cancellationToken).ConfigureAwait(false);
        if (snapshot is null)
            throw new InvalidDataException("The save file is empty.");
        if (snapshot.Version != GameSnapshot.CurrentVersion)
            throw new NotSupportedException($"Save version {snapshot.Version} is not supported.");

        return createGame(snapshot);
    }

    private string GetSlotPath(string slot) => Path.Combine(saveDirectory, slot + ".json");

    private static void ValidateSlot(string slot)
    {
        if (!IsValidSlotName(slot))
            throw new ArgumentException(
                $"Invalid save slot '{slot}'. Use 1-{MaxSlotLength} letters, digits, '-' or '_'.",
                nameof(slot));
    }
}

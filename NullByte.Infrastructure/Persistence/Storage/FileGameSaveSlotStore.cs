using NullByte.Core.Persistence;

namespace NullByte.Infrastructure.Persistence.Storage;

/// <summary>
/// Stores each save slot as an independent versioned JSON document.
/// Writes are staged in the destination directory and moved into place only
/// after the complete document has been flushed and closed. Replacements retain
/// the previous document as a single-generation backup.
/// </summary>
public sealed class FileGameSaveSlotStore : IGameSaveSlotStore
{
    public const string AutosaveSlotName = GameSaveSlotNames.Autosave;

    private const int MaximumSlotNameLength = 48;
    private readonly GameSaveSerializer serializer;
    private readonly string directoryPath;

    public FileGameSaveSlotStore(GameSaveSerializer serializer)
        : this(serializer, GetDefaultDirectoryPath())
    {
    }

    /// <summary>
    /// Creates a slot store targeting an explicit directory. The path is injectable
    /// so callers and tests can choose an appropriate storage location.
    /// </summary>
    public FileGameSaveSlotStore(GameSaveSerializer serializer, string directoryPath)
    {
        ArgumentNullException.ThrowIfNull(serializer);
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);

        this.serializer = serializer;
        this.directoryPath = Path.GetFullPath(directoryPath);
    }

    public string DirectoryPath => directoryPath;

    public static string GetDefaultDirectoryPath()
    {
        var applicationDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        if (string.IsNullOrWhiteSpace(applicationDataPath))
        {
            throw new InvalidOperationException(
                "The per-user application data directory is not available.");
        }

        return Path.Combine(applicationDataPath, "NullByte", "Saves");
    }

    public async Task SaveAsync(
        string slotName,
        GameSaveSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        cancellationToken.ThrowIfCancellationRequested();

        var validatedName = ValidateSlotName(slotName);
        var json = serializer.Serialize(snapshot);
        Directory.CreateDirectory(directoryPath);

        var destinationPath = GetSlotPath(validatedName);
        var temporaryPath = Path.Combine(
            directoryPath,
            $".{Path.GetFileName(destinationPath)}.{Guid.NewGuid():N}.tmp");
        var temporaryBackupPath = Path.Combine(
            directoryPath,
            $".{Path.GetFileName(destinationPath)}.{Guid.NewGuid():N}.backup.tmp");

        try
        {
            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await using var writer = new StreamWriter(stream);
                await writer.WriteAsync(json.AsMemory(), cancellationToken);
                await writer.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(destinationPath))
            {
                var backupPath = GetBackupPath(validatedName);
                File.Copy(destinationPath, temporaryBackupPath);
                File.Move(temporaryBackupPath, backupPath, overwrite: true);
            }

            File.Move(temporaryPath, destinationPath, overwrite: true);
        }
        finally
        {
            TryDeleteTemporaryFile(temporaryPath);
            TryDeleteTemporaryFile(temporaryBackupPath);
        }
    }

    public async Task<GameSaveSnapshot> LoadAsync(
        string slotName,
        CancellationToken cancellationToken = default)
    {
        var path = GetSlotPath(ValidateSlotName(slotName));
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read | FileShare.Delete,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        using var reader = new StreamReader(stream);
        var json = await reader.ReadToEndAsync(cancellationToken);
        return serializer.Deserialize(json);
    }

    public async Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Directory.Exists(directoryPath))
            return [];

        var slots = new List<GameSaveSlotInfo>();
        foreach (var path in Directory.EnumerateFiles(directoryPath, "*.json", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = Path.GetFileNameWithoutExtension(path);
            if (!IsValidSlotName(name))
                continue;

            TimeSpan? elapsedGameTime = null;
            try
            {
                var snapshot = await LoadAsync(name, cancellationToken);
                elapsedGameTime = snapshot.ElapsedGameTime;
            }
            catch (SaveFormatException)
            {
                // Keep malformed saves visible in the list so they can be identified
                // and deleted rather than silently hiding user data.
            }

            var savedAt = new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero);
            slots.Add(new GameSaveSlotInfo(
                name,
                savedAt,
                elapsedGameTime,
                string.Equals(name, AutosaveSlotName, StringComparison.OrdinalIgnoreCase)));
        }

        return slots
            .OrderByDescending(slot => slot.SavedAt)
            .ThenBy(slot => slot.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public Task DeleteAsync(
        string slotName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validatedName = ValidateSlotName(slotName);
        if (string.Equals(validatedName, AutosaveSlotName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The autosave slot cannot be deleted.");
        }

        File.Delete(GetSlotPath(validatedName));
        return Task.CompletedTask;
    }

    private string GetSlotPath(string slotName) =>
        Path.Combine(directoryPath, $"{slotName}.json");

    private string GetBackupPath(string slotName) =>
        $"{GetSlotPath(slotName)}.bak";

    private static string ValidateSlotName(string slotName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotName);
        var normalizedName = slotName.Trim();
        if (!IsValidSlotName(normalizedName))
        {
            throw new ArgumentException(
                $"Save slot names must be 1-{MaximumSlotNameLength} characters and contain only letters, numbers, spaces, '-' or '_'.",
                nameof(slotName));
        }

        return normalizedName;
    }

    private static bool IsValidSlotName(string slotName)
    {
        if (string.IsNullOrWhiteSpace(slotName) ||
            slotName.Length > MaximumSlotNameLength ||
            slotName is "." or "..")
        {
            return false;
        }

        return slotName.All(character =>
            char.IsLetterOrDigit(character) ||
            character is ' ' or '-' or '_');
    }

    private static void TryDeleteTemporaryFile(string temporaryPath)
    {
        try
        {
            File.Delete(temporaryPath);
        }
        catch (IOException)
        {
            // Preserve the original save/write exception. A stale temporary file is harmless.
        }
        catch (UnauthorizedAccessException)
        {
            // Preserve the original save/write exception.
        }
    }
}

using NullByte.Core.Persistence;
using System.Text;

namespace NullByte.Infrastructure.Persistence.Storage;

/// <summary>
/// Stores the current game save in one deterministic local file.
/// Writes are staged in the destination directory and moved into place only after
/// the complete document has been flushed and closed.
/// </summary>
public sealed class GameSaveFileStore : IGameSaveStore
{
    private const string SaveFileName = "save.json";

    private readonly GameSaveSerializer serializer;
    private readonly string filePath;

    public GameSaveFileStore(GameSaveSerializer serializer)
        : this(serializer, GetDefaultFilePath())
    {
    }

    /// <summary>
    /// Creates a store targeting an explicit file path. The path is injectable so
    /// callers and tests can choose an appropriate storage location.
    /// </summary>
    public GameSaveFileStore(GameSaveSerializer serializer, string filePath)
    {
        ArgumentNullException.ThrowIfNull(serializer);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        this.serializer = serializer;
        this.filePath = Path.GetFullPath(filePath);
    }

    public string FilePath => filePath;

    /// <summary>
    /// Returns the default per-user save location.
    /// </summary>
    public static string GetDefaultFilePath()
    {
        var applicationDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        if (string.IsNullOrWhiteSpace(applicationDataPath))
        {
            throw new InvalidOperationException(
                "The per-user application data directory is not available.");
        }

        return Path.Combine(applicationDataPath, "NullByte", SaveFileName);
    }

    public async Task SaveAsync(
        GameSaveSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        cancellationToken.ThrowIfCancellationRequested();

        var json = serializer.Serialize(snapshot);
        var directory = Path.GetDirectoryName(filePath)
            ?? throw new InvalidOperationException("The save file path has no parent directory.");

        Directory.CreateDirectory(directory);

        var temporaryPath = Path.Combine(
            directory,
            $".{Path.GetFileName(filePath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            var bytes = Encoding.UTF8.GetBytes(json);

            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await stream.WriteAsync(bytes, cancellationToken);
                await stream.FlushAsync(cancellationToken);

                // Flush the file contents to the underlying device before the rename.
                stream.Flush(flushToDisk: true);
            }

            // The temporary file is in the same directory, so this is a same-volume
            // rename. The previous save remains in place until the complete file is ready.
            File.Move(temporaryPath, filePath, overwrite: true);
        }
        finally
        {
            TryDeleteTemporaryFile(temporaryPath);
        }
    }

    public async Task<GameSaveSnapshot> LoadAsync(
        CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read | FileShare.Delete,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var json = await reader.ReadToEndAsync(cancellationToken);

        return serializer.Deserialize(json);
    }

    private static void TryDeleteTemporaryFile(string temporaryPath)
    {
        try
        {
            File.Delete(temporaryPath);
        }
        catch (IOException)
        {
            // Preserve the original save/write exception. A stale temporary file is
            // harmless and will not be considered by LoadAsync.
        }
        catch (UnauthorizedAccessException)
        {
            // Preserve the original save/write exception.
        }
    }
}

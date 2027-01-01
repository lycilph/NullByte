using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace NullByte.Presentation.Content;

/// <summary>
/// Serializes readers and the atomic content-root swap through a per-root named mutex
/// and restores or cleans up interrupted publish transactions before a pack is read.
/// </summary>
internal static class ContentRootTransaction
{
    private const string PreviousSuffix = ".previous";
    private const string StageMarker = ".stage-";

    public static T Read<T>(string contentRoot, Func<T> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        using var mutex = Acquire(contentRoot);
        RecoverLocked(contentRoot, cleanStages: true);
        return read();
    }

    public static void Read(string contentRoot, Action read)
    {
        ArgumentNullException.ThrowIfNull(read);
        using var mutex = Acquire(contentRoot);
        RecoverLocked(contentRoot, cleanStages: true);
        read();
    }

    public static IDisposable Acquire(string contentRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRoot);
        var root = NormalizeRoot(contentRoot);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(root.ToUpperInvariant())));
        var mutex = new Mutex(false, $"Local\\NullByte.Content.{hash}");
        try
        {
            mutex.WaitOne();
        }
        catch (AbandonedMutexException)
        {
            // The previous owner died mid-transaction; recovery runs after acquisition.
        }
        return new MutexLease(mutex);
    }

    public static void RecoverLocked(string contentRoot, bool cleanStages)
    {
        var root = NormalizeRoot(contentRoot);
        var parent = Path.GetDirectoryName(root);
        if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent))
            return;

        var name = Path.GetFileName(root);
        var previous = Path.Combine(parent, $".{name}{PreviousSuffix}");
        if (Directory.Exists(previous))
        {
            if (!Directory.Exists(root))
            {
                try
                {
                    Directory.Move(previous, root);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
            else
            {
                TryDeleteDirectory(previous);
            }
        }

        if (!cleanStages)
            return;

        var prefix = $".{name}{StageMarker}";
        try
        {
            foreach (var directory in Directory.EnumerateDirectories(parent, $"{prefix}*"))
                TryDeleteDirectory(directory);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public static string CreateStageDirectory(string contentRoot)
    {
        var root = NormalizeRoot(contentRoot);
        var parent = Path.GetDirectoryName(root)
            ?? throw new IOException($"Content root '{root}' has no parent directory.");
        var name = Path.GetFileName(root);
        var stage = Path.Combine(parent, $".{name}{StageMarker}{Guid.NewGuid():N}");
        Directory.CreateDirectory(stage);
        return stage;
    }

    public static string PreviousPath(string contentRoot)
    {
        var root = NormalizeRoot(contentRoot);
        var parent = Path.GetDirectoryName(root)
            ?? throw new IOException($"Content root '{root}' has no parent directory.");
        return Path.Combine(parent, $".{Path.GetFileName(root)}{PreviousSuffix}");
    }

    public static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public static string NormalizeRoot(string contentRoot) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(contentRoot));

    private sealed class MutexLease : IDisposable
    {
        private Mutex? mutex;

        public MutexLease(Mutex mutex) => this.mutex = mutex;

        public void Dispose()
        {
            var owned = Interlocked.Exchange(ref mutex, null);
            if (owned is null)
                return;
            try
            {
                owned.ReleaseMutex();
            }
            finally
            {
                owned.Dispose();
            }
        }
    }
}

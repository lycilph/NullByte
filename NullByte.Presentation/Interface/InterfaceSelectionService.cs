using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Projection;
using NullByte.Presentation.Settings;

namespace NullByte.Presentation.Interface;

/// <summary>
/// Tracks the persistent presentation interface preference, falling back to classic
/// whenever the active game does not own the Enhanced presentation unlock.
/// View updates only compute in-memory state; preference writes are serialized off
/// the view callback through one background writer.
/// </summary>
public sealed class InterfaceSelectionService : IInterfaceSelection, IDisposable
{
    private readonly ISettingsService settings;
    private readonly IDispatcher dispatcher;
    private readonly ViewProjection projection;
    private readonly Lock gate = new();
    private Task writeTail = Task.CompletedTask;
    private InterfaceKind effectiveInterface;
    private InterfaceKind storedPreference;
    private bool isEnhancedUnlocked;
    private int disposed;

    public InterfaceSelectionService(
        IGame game,
        ISettingsService settings,
        IDispatcher dispatcher)
        : this(game, settings, dispatcher, settings?.Load().Interface)
    {
    }

    public InterfaceSelectionService(
        IGame game,
        ISettingsService settings,
        IDispatcher dispatcher,
        string? initialPreference)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.settings = settings;
        this.dispatcher = dispatcher;
        storedPreference = InterfaceKinds.ParseOrDefault(initialPreference);
        effectiveInterface = storedPreference;
        projection = ViewProjection.Bind(
            game,
            dispatcher,
            static view => view.Hardware,
            Apply);
    }

    public InterfaceKind EffectiveInterface
    {
        get
        {
            lock (gate)
                return effectiveInterface;
        }
    }

    public InterfaceKind StoredPreference
    {
        get
        {
            lock (gate)
                return storedPreference;
        }
    }

    public bool IsEnhancedUnlocked
    {
        get
        {
            lock (gate)
                return isEnhancedUnlocked;
        }
    }

    public event Action? Changed;

    public IReadOnlyList<InterfaceOption> GetOptions()
    {
        InterfaceKind effective;
        bool unlocked;
        lock (gate)
        {
            effective = effectiveInterface;
            unlocked = isEnhancedUnlocked;
        }

        return
        [
            new InterfaceOption(
                InterfaceKind.Classic,
                InterfaceKinds.ToDisplayName(InterfaceKind.Classic),
                true,
                effective == InterfaceKind.Classic),
            new InterfaceOption(
                InterfaceKind.Enhanced,
                InterfaceKinds.ToDisplayName(InterfaceKind.Enhanced),
                unlocked,
                effective == InterfaceKind.Enhanced)
        ];
    }

    public async Task<InterfaceSelectionResult> SelectAsync(
        InterfaceKind kind,
        CancellationToken cancellationToken = default)
    {
        Task<Exception?> write;
        lock (gate)
        {
            if (disposed != 0)
                return InterfaceSelectionResult.Rejected("Interface selection is no longer available.");
            if (!Enum.IsDefined(kind))
                return InterfaceSelectionResult.Rejected("Unknown interface.");
            if (kind == InterfaceKind.Enhanced && !isEnhancedUnlocked)
                return InterfaceSelectionResult.Rejected(EnhancedLockedMessage);
            if (storedPreference == kind && effectiveInterface == kind)
                return InterfaceSelectionResult.Success();

            write = ScheduleWriteLocked(kind);
        }

        var error = await write.ConfigureAwait(false);
        if (error is not null)
            return InterfaceSelectionResult.Rejected($"Unable to save interface preference: {error.Message}");

        return CompleteSelection(kind);
    }

    /// <summary>Completes after all queued preference writes have finished.</summary>
    public Task FlushWritesAsync()
    {
        lock (gate)
            return writeTail;
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed != 0)
                return;
            disposed = 1;
        }

        projection.Dispose();
        Changed = null;
    }

    private InterfaceSelectionResult CompleteSelection(InterfaceKind kind)
    {
        var changed = false;
        var lockedRejection = false;
        lock (gate)
        {
            if (disposed != 0)
                return InterfaceSelectionResult.Rejected("Interface selection is no longer available.");

            if (kind == InterfaceKind.Enhanced && !isEnhancedUnlocked)
            {
                lockedRejection = true;
                if (storedPreference != InterfaceKind.Classic)
                {
                    storedPreference = InterfaceKind.Classic;
                    changed = true;
                }
                if (effectiveInterface != InterfaceKind.Classic)
                {
                    effectiveInterface = InterfaceKind.Classic;
                    changed = true;
                }
                _ = ScheduleWriteLocked(InterfaceKind.Classic);
            }
            else
            {
                if (storedPreference != kind)
                {
                    storedPreference = kind;
                    changed = true;
                }

                var nextEffective = kind == InterfaceKind.Enhanced && isEnhancedUnlocked
                    ? InterfaceKind.Enhanced
                    : InterfaceKind.Classic;
                if (effectiveInterface != nextEffective)
                {
                    effectiveInterface = nextEffective;
                    changed = true;
                }
            }
        }

        if (changed)
            RaiseChanged();
        return lockedRejection
            ? InterfaceSelectionResult.Rejected(EnhancedLockedMessage)
            : InterfaceSelectionResult.Success();
    }

    private void Apply(HardwareView? hardware)
    {
        var changed = false;
        var scheduleNormalization = false;
        lock (gate)
        {
            if (disposed != 0)
                return;

            var unlocked = hardware?.PresentationUnlockIds.Contains(
                PresentationUnlockIds.EnhancedInterface,
                StringComparer.Ordinal) == true;
            if (unlocked != isEnhancedUnlocked)
            {
                isEnhancedUnlocked = unlocked;
                changed = true;
            }

            if (storedPreference == InterfaceKind.Enhanced && !isEnhancedUnlocked)
            {
                storedPreference = InterfaceKind.Classic;
                changed = true;
                scheduleNormalization = true;
            }

            var nextEffective = storedPreference == InterfaceKind.Enhanced && isEnhancedUnlocked
                ? InterfaceKind.Enhanced
                : InterfaceKind.Classic;
            if (effectiveInterface != nextEffective)
            {
                effectiveInterface = nextEffective;
                changed = true;
            }

            if (scheduleNormalization)
                _ = ScheduleWriteLocked(InterfaceKind.Classic);
        }

        if (changed && Volatile.Read(ref disposed) == 0)
            Changed?.Invoke();
    }

    private void RaiseChanged()
    {
        dispatcher.Post(() =>
        {
            if (Volatile.Read(ref disposed) == 0)
                Changed?.Invoke();
        });
    }

    private Task<Exception?> ScheduleWriteLocked(InterfaceKind kind)
    {
        var completion = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var previous = writeTail;
        writeTail = previous.ContinueWith(
            _ => Persist(kind, completion),
            CancellationToken.None,
            TaskContinuationOptions.None,
            TaskScheduler.Default);
        return completion.Task;
    }

    private void Persist(InterfaceKind kind, TaskCompletionSource<Exception?> completion)
    {
        try
        {
            settings.Save(new PresentationSettings
            {
                Interface = InterfaceKinds.ToPreference(kind)
            });
            completion.TrySetResult(null);
        }
        catch (Exception exception)
        {
            completion.TrySetResult(exception);
        }
    }

    private const string EnhancedLockedMessage =
        "The Enhanced interface is locked. Requires the Kestrel-IX cyberdeck.";
}

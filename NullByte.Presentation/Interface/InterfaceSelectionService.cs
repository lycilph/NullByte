using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Settings;

namespace NullByte.Presentation.Interface;

/// <summary>
/// Tracks the persistent presentation interface preference, falling back to classic
/// whenever the active game does not own the Enhanced presentation unlock.
/// </summary>
public sealed class InterfaceSelectionService : IInterfaceSelection, IDisposable
{
    private readonly IGame game;
    private readonly ISettingsService settings;
    private readonly IDispatcher dispatcher;
    private readonly IDisposable subscription;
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

        this.game = game;
        this.settings = settings;
        this.dispatcher = dispatcher;
        storedPreference = InterfaceKinds.ParseOrDefault(initialPreference);
        effectiveInterface = storedPreference;
        ApplyView(game.Current);
        subscription = game.Views.Subscribe(view => dispatcher.Post(() => ApplyView(view)));
    }

    public InterfaceKind EffectiveInterface => effectiveInterface;

    public InterfaceKind StoredPreference => storedPreference;

    public bool IsEnhancedUnlocked => isEnhancedUnlocked;

    public event Action? Changed;

    public IReadOnlyList<InterfaceOption> GetOptions() =>
    [
        new InterfaceOption(
            InterfaceKind.Classic,
            InterfaceKinds.ToDisplayName(InterfaceKind.Classic),
            true,
            effectiveInterface == InterfaceKind.Classic),
        new InterfaceOption(
            InterfaceKind.Enhanced,
            InterfaceKinds.ToDisplayName(InterfaceKind.Enhanced),
            isEnhancedUnlocked,
            effectiveInterface == InterfaceKind.Enhanced)
    ];

    public Task<InterfaceSelectionResult> SelectAsync(
        InterfaceKind kind,
        CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref disposed) != 0)
            return Task.FromResult(InterfaceSelectionResult.Rejected("Interface selection is no longer available."));
        if (!Enum.IsDefined(kind))
            return Task.FromResult(InterfaceSelectionResult.Rejected("Unknown interface."));
        if (kind == InterfaceKind.Enhanced && !isEnhancedUnlocked)
            return Task.FromResult(InterfaceSelectionResult.Rejected(EnhancedLockedMessage));
        if (storedPreference == kind && effectiveInterface == kind)
            return Task.FromResult(InterfaceSelectionResult.Success());

        try
        {
            settings.Save(new PresentationSettings
            {
                Interface = InterfaceKinds.ToPreference(kind)
            });
        }
        catch (Exception exception)
        {
            return Task.FromResult(
                InterfaceSelectionResult.Rejected($"Unable to save interface preference: {exception.Message}"));
        }

        storedPreference = kind;
        effectiveInterface = kind;
        Changed?.Invoke();
        return Task.FromResult(InterfaceSelectionResult.Success());
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        subscription.Dispose();
        Changed = null;
    }

    private void ApplyView(GameView view)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        var unlocked = view.Hardware?.PresentationUnlockIds.Contains(
            PresentationUnlockIds.EnhancedInterface,
            StringComparer.Ordinal) == true;
        var changed = false;
        if (unlocked != isEnhancedUnlocked)
        {
            isEnhancedUnlocked = unlocked;
            changed = true;
        }

        if (storedPreference == InterfaceKind.Enhanced && !isEnhancedUnlocked)
        {
            storedPreference = InterfaceKind.Classic;
            changed = true;
            SavePreferenceIgnoringErrors(InterfaceKind.Classic);
        }

        var nextEffective = storedPreference == InterfaceKind.Enhanced && isEnhancedUnlocked
            ? InterfaceKind.Enhanced
            : InterfaceKind.Classic;
        if (effectiveInterface != nextEffective)
        {
            effectiveInterface = nextEffective;
            changed = true;
        }

        if (changed)
            Changed?.Invoke();
    }

    private void SavePreferenceIgnoringErrors(InterfaceKind kind)
    {
        try
        {
            settings.Save(new PresentationSettings
            {
                Interface = InterfaceKinds.ToPreference(kind)
            });
        }
        catch (Exception)
        {
            // Falling back to classic remains safe even if the normalization write fails.
        }
    }

    private const string EnhancedLockedMessage =
        "The Enhanced interface is locked. Requires the Kestrel-IX cyberdeck.";
}

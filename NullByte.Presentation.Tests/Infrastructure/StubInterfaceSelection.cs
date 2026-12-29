using NullByte.Presentation.Interface;
using NullByte.Presentation.Settings;

namespace NullByte.Presentation.Tests.Infrastructure;

internal sealed class StubInterfaceSelection : IInterfaceSelection
{
    public StubInterfaceSelection(
        InterfaceKind effective = InterfaceKind.Enhanced,
        bool enhancedUnlocked = true)
    {
        EffectiveInterface = effective;
        StoredPreference = effective;
        IsEnhancedUnlocked = enhancedUnlocked;
    }

    public InterfaceKind EffectiveInterface { get; set; }

    public InterfaceKind StoredPreference { get; private set; }

    public bool IsEnhancedUnlocked { get; }

    public event Action? Changed;

    public IReadOnlyList<InterfaceOption> GetOptions() => [];

    public Task<InterfaceSelectionResult> SelectAsync(
        InterfaceKind kind,
        CancellationToken cancellationToken = default)
    {
        StoredPreference = kind;
        EffectiveInterface = kind;
        Changed?.Invoke();
        return Task.FromResult(InterfaceSelectionResult.Success());
    }

    public void SetEffective(InterfaceKind kind)
    {
        EffectiveInterface = kind;
        Changed?.Invoke();
    }
}

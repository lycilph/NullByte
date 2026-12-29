using NullByte.Presentation.Settings;

namespace NullByte.Presentation.Application.Interface;

public sealed record InterfaceOption(
    InterfaceKind Kind,
    string Name,
    bool IsAvailable,
    bool IsCurrent);

public sealed record InterfaceSelectionResult(bool IsSuccess, string? Message = null)
{
    public static InterfaceSelectionResult Success() => new(true);

    public static InterfaceSelectionResult Rejected(string message) => new(false, message);
}

public interface IInterfaceSelection
{
    InterfaceKind EffectiveInterface { get; }

    InterfaceKind StoredPreference { get; }

    bool IsEnhancedUnlocked { get; }

    event Action? Changed;

    IReadOnlyList<InterfaceOption> GetOptions();

    Task<InterfaceSelectionResult> SelectAsync(
        InterfaceKind kind,
        CancellationToken cancellationToken = default);
}

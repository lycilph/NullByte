using NullByte.Presentation.Application.Interface;

namespace NullByte.Presentation.Application.Composition;

/// <summary>
/// Minimal application-facing boundary for one independently composed interface.
/// Exposes only the interface root and host-needed lifecycle hooks, never pages or editor types.
/// </summary>
public interface IInterfacePresentation : IDisposable
{
    InterfaceKind Kind { get; }

    object RootViewModel { get; }

    Task WarmUpAsync(CancellationToken cancellationToken = default);

    Task<bool> ConfirmShutdownAsync();
}

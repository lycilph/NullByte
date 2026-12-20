using NullByte.Core.Contracts;

namespace NullByte.Presentation.Persistence;

public interface ISaveGameService
{
    Task SaveAsync(IGame game, string slot, CancellationToken cancellationToken = default);

    Task<IGame> LoadAsync(string slot, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ListSlotsAsync(CancellationToken cancellationToken = default);
}

using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;

namespace NullByte.Presentation.Persistence;

public interface ISaveGameService
{
    Task SaveAsync(IGame game, string slot, CancellationToken cancellationToken = default);

    Task<IGame> LoadAsync(string slot, CancellationToken cancellationToken = default);

    Task LoadAndReplaceAsync(
        string slot,
        Func<IGame, Task> beforeReplace,
        Action<IGame> replace,
        CancellationToken cancellationToken = default);

    Task NewGameAndReplaceAsync(
        ProgressionMode mode,
        Func<ProgressionMode, IGame> createGame,
        Func<IGame, Task> beforeReplace,
        Action<IGame> replace,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ListSlotsAsync(CancellationToken cancellationToken = default);
}

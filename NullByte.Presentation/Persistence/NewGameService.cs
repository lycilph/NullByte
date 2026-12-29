using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Scripting;

namespace NullByte.Presentation.Persistence;

public sealed record NewGameResult(bool IsSuccess, string? Message = null)
{
    public static NewGameResult Success() => new(true);

    public static NewGameResult Failure(string message) => new(false, message);
}

public interface INewGameService
{
    event Action? GameStarted;

    Task<NewGameResult> StartNewGameAsync(
        GameMode mode,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Shared Presentation operation for starting a new Tutorial or Freeplay game from the
/// terminal or Enhanced Settings. Serialized with save/load through the save service.
/// </summary>
public sealed class NewGameService : INewGameService
{
    private readonly IGameSession session;
    private readonly ScriptRuntime scripts;
    private readonly ISaveGameService saves;
    private readonly Func<GameMode, IGame> createGame;

    public event Action? GameStarted;

    public NewGameService(
        IGameSession session,
        ScriptRuntime scripts,
        ISaveGameService saves,
        Func<GameMode, IGame> createGame)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(scripts);
        ArgumentNullException.ThrowIfNull(saves);
        ArgumentNullException.ThrowIfNull(createGame);
        this.session = session;
        this.scripts = scripts;
        this.saves = saves;
        this.createGame = createGame;
    }

    public async Task<NewGameResult> StartNewGameAsync(
        GameMode mode,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(mode))
            return NewGameResult.Failure($"Unknown progression mode '{mode}'.");

        try
        {
            await saves.NewGameAndReplaceAsync(
                mode,
                createGame,
                _ => scripts.SuspendAsync(),
                replacement => session.Replace(replacement),
                cancellationToken).ConfigureAwait(false);
            GameStarted?.Invoke();
            return NewGameResult.Success();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return NewGameResult.Failure(exception.Message);
        }
    }
}

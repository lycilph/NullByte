using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Presentation.Terminal;

namespace NullByte.Presentation.Persistence;

public sealed record NewGameResult(bool IsSuccess, string? Message = null)
{
    public static NewGameResult Success() => new(true);

    public static NewGameResult Failure(string message) => new(false, message);
}

public interface INewGameService
{
    Task<NewGameResult> StartNewGameAsync(
        ProgressionMode mode,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Shared Presentation operation for starting a new Tutorial or Freeplay game from the
/// terminal or Enhanced Settings. Serialized with save/load through the save service.
/// </summary>
public sealed class NewGameService : INewGameService
{
    private readonly IGameSession session;
    private readonly ScriptRunner scripts;
    private readonly ISaveGameService saves;
    private readonly Func<ProgressionMode, IGame> createGame;

    public NewGameService(
        IGameSession session,
        ScriptRunner scripts,
        ISaveGameService saves,
        Func<ProgressionMode, IGame> createGame)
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
        ProgressionMode mode,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(mode))
            return NewGameResult.Failure($"Unknown progression mode '{mode}'.");

        try
        {
            await saves.NewGameAndReplaceAsync(
                mode,
                createGame,
                _ => scripts.CancelAllAsync(),
                replacement => session.Replace(replacement),
                cancellationToken).ConfigureAwait(false);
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

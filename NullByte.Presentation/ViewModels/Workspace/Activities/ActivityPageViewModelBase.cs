using NullByte.Core.Gameplay.Activities;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;

namespace NullByte.ViewModels.Workspace.Activities;

/// <summary>
/// Shared lifecycle for the Work, Study, Training and Crime pages. While a page is visible it follows the
/// published game view for values that change every tick and reloads its configuration when the game
/// publishes <see cref="ActivityConfigurationChangedEvent"/> (skill level, employment or rank changes).
/// </summary>
public abstract class ActivityPageViewModelBase : GamePageViewModelBase
{
    private int refreshRunning;
    private int refreshRequested;

    protected ActivityPageViewModelBase(IGameSession session) : base(session)
    {
    }

    protected override bool ObservesEvents => true;

    /// <summary>
    /// Reloads the page's data. Requests made while a load is running are coalesced into one more load
    /// afterwards, so a change published during a load is never missed.
    /// </summary>
    public async Task RefreshAsync()
    {
        Volatile.Write(ref refreshRequested, 1);
        while (Volatile.Read(ref refreshRequested) == 1)
        {
            if (Interlocked.CompareExchange(ref refreshRunning, 1, 0) != 0) return;

            try
            {
                while (Interlocked.Exchange(ref refreshRequested, 0) == 1)
                {
                    if (!IsActive) break;

                    try
                    {
                        await LoadAsync(Session.Current, Session.Queries).ConfigureAwait(false);
                    }
                    catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
                    {
                        System.Diagnostics.Trace.TraceError("Could not refresh the activity page: {0}", exception);
                    }
                }
            }
            finally
            {
                Volatile.Write(ref refreshRunning, 0);
            }
        }
    }

    /// <summary>Queries what the page needs and hands the result to <see cref="GamePageViewModelBase.ApplyAsync"/>.</summary>
    protected abstract Task LoadAsync(IGame game, IGameQueries queries);

    protected override void OnGameBound(IGame game) => RequestRefresh();

    protected override void OnGameEvent(GameEvent gameEvent)
    {
        if (gameEvent is ActivityConfigurationChangedEvent)
            RequestRefresh();
    }

    protected async Task SubmitAsync(ICommand<string> command, string fallbackMessage)
    {
        var result = await SubmitUiAsync(command, "The active game changed before the request completed.");
        if (result is null) return;

        Status = result.IsSuccess ? result.Value! : result.Message ?? fallbackMessage;
    }

    private void RequestRefresh() => _ = RefreshAsync();
}

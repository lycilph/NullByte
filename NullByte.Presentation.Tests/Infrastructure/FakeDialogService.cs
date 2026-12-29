using NullByte.Core.Gameplay;
using NullByte.Presentation.Shared.Dialogs;

namespace NullByte.Presentation.Tests.Infrastructure;

internal sealed class FakeDialogService : IDialogService
{
    public Queue<bool> Results { get; } = new();

    public Queue<GameMode?> NewGameModes { get; } = new();

    public int Calls { get; private set; }

    public string LastMessage { get; private set; } = string.Empty;

    public string LastTitle { get; private set; } = string.Empty;

    public object? LastDialog { get; private set; }

    public void CancelActive()
    {
    }

    public Task<TResult> ShowAsync<TResult>(
        DialogViewModel<TResult> dialog,
        CancellationToken cancellationToken = default)
    {
        Calls++;
        LastDialog = dialog;
        if (dialog is MessageDialogViewModel message)
        {
            LastTitle = message.Title;
            LastMessage = message.Message;
        }
        else if (dialog is NewGameDialogViewModel newGame)
        {
            LastTitle = newGame.Title;
            LastMessage = newGame.Message;
        }

        if (typeof(TResult) == typeof(GameMode?))
        {
            var mode = NewGameModes.Count > 0 ? NewGameModes.Dequeue() : null;
            return Task.FromResult((TResult)(object?)mode!);
        }

        var result = Results.Count > 0 ? Results.Dequeue() : default;
        if (typeof(TResult) == typeof(bool) && result is bool value)
            return Task.FromResult((TResult)(object)value);
        return Task.FromResult<TResult>(default!);
    }
}

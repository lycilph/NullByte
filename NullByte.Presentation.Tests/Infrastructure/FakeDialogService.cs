using NullByte.Presentation.Dialogs;

namespace NullByte.Presentation.Tests.Infrastructure;

internal sealed class FakeDialogService : IDialogService
{
    public Queue<bool> Results { get; } = new();

    public int Calls { get; private set; }

    public string LastMessage { get; private set; } = string.Empty;

    public string LastTitle { get; private set; } = string.Empty;

    public object? LastDialog { get; private set; }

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

        var result = Results.Count > 0 ? Results.Dequeue() : default;
        if (typeof(TResult) == typeof(bool) && result is bool value)
            return Task.FromResult((TResult)(object)value);
        return Task.FromResult<TResult>(default!);
    }
}

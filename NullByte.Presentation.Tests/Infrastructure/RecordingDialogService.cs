using NullByte.Presentation.Shared.Dialogs;

namespace NullByte.Presentation.Tests.Infrastructure;

internal sealed class RecordingDialogService : IDialogService
{
    private static readonly IDisposable EmptyRegistration = new NoOpDisposable();

    public bool ConfirmationResult { get; set; } = true;

    public List<string> Messages { get; } = [];

    public int ConfirmCount { get; private set; }

    public Task<TResult> ShowAsync<TResult>(
        DialogViewModel<TResult> dialog,
        CancellationToken cancellationToken = default)
    {
        if (dialog is MessageDialogViewModel message)
        {
            Messages.Add($"{message.Title}\n{message.Message}");
            ConfirmCount++;
            if (typeof(TResult) == typeof(bool))
                return Task.FromResult((TResult)(object)ConfirmationResult);
        }
        return Task.FromResult(default(TResult)!);
    }

    public IDisposable RegisterView(Type viewModelType, Func<object> viewFactory) => EmptyRegistration;

    public void CancelActive()
    {
    }

    private sealed class NoOpDisposable : IDisposable
    {
        public void Dispose()
        {
        }
    }
}

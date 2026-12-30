namespace NullByte.Presentation.Shared.Dialogs;

public sealed class NullDialogService : IDialogService
{
    private static readonly IDisposable EmptyRegistration = new NoOpDisposable();

    public Task<TResult> ShowAsync<TResult>(
        DialogViewModel<TResult> dialog,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(default(TResult)!);

    public IDisposable RegisterView(Type viewModelType, Func<object> viewFactory)
    {
        ArgumentNullException.ThrowIfNull(viewModelType);
        ArgumentNullException.ThrowIfNull(viewFactory);
        return EmptyRegistration;
    }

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

namespace NullByte.Presentation.Shared.Dialogs;

public sealed class NullDialogService : IDialogService
{
    public Task<TResult> ShowAsync<TResult>(
        DialogViewModel<TResult> dialog,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(default(TResult)!);

    public void CancelActive()
    {
    }
}

namespace NullByte.Presentation.Shared.Dialogs;

public interface IDialogService
{
    Task<TResult> ShowAsync<TResult>(
        DialogViewModel<TResult> dialog,
        CancellationToken cancellationToken = default);

    IDisposable RegisterView(Type viewModelType, Func<object> viewFactory);

    void CancelActive();
}

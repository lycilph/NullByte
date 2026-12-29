namespace NullByte.Presentation.Dialogs;

public interface IDialogService
{
    Task<TResult> ShowAsync<TResult>(
        DialogViewModel<TResult> dialog,
        CancellationToken cancellationToken = default);
}

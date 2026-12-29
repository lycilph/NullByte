using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.Shared.Dialogs;

public abstract class DialogViewModel<TResult> : ObservableObject, IDialogViewModel
{
    private readonly TaskCompletionSource<TResult> completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public virtual double Width => 520;

    public Task<TResult> Completion => completion.Task;

    public abstract void Cancel();

    protected bool Complete(TResult result) => completion.TrySetResult(result);
}

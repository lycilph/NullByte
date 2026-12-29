using CommunityToolkit.Mvvm.Input;

namespace NullByte.Presentation.Shared.Dialogs;

public sealed class MessageDialogViewModel : DialogViewModel<bool>
{
    public MessageDialogViewModel(
        string title,
        string message,
        DialogMessageKind kind,
        string? confirmLabel = null,
        string? cancelLabel = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(message);

        Title = title;
        Message = message;
        Kind = kind;
        Header = kind switch
        {
            DialogMessageKind.Information => "NULLBYTE  //  SYSTEM MESSAGE",
            DialogMessageKind.Error => "NULLBYTE  //  SYSTEM ERROR",
            DialogMessageKind.Confirmation => "NULLBYTE  //  CONFIRM ACTION",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        ConfirmLabel = confirmLabel ?? (kind == DialogMessageKind.Confirmation ? "YES" : "ACKNOWLEDGE");
        CancelLabel = cancelLabel ?? "NO";
        ConfirmCommand = new RelayCommand(() => Complete(true));
        CancelCommand = new RelayCommand(Cancel);
    }

    public string Title { get; }

    public string Message { get; }

    public DialogMessageKind Kind { get; }

    public string Header { get; }

    public string ConfirmLabel { get; }

    public string CancelLabel { get; }

    public bool IsConfirmation => Kind == DialogMessageKind.Confirmation;

    public IRelayCommand ConfirmCommand { get; }

    public IRelayCommand CancelCommand { get; }

    public override void Cancel() => Complete(false);
}

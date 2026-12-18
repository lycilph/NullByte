namespace NullByte.ContentEditor.Services.Dialogs;

/// <summary>Application boundary for presenting user-facing messages and confirmations.</summary>
public interface IDialogService
{
    Task ShowMessageAsync(string title, string message);
    Task<bool> ConfirmAsync(string title, string message);
}
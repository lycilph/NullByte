namespace NullByte.ContentEditor.Services.Dialogs;

/// <summary>Application boundary for file selection and user-facing messages.</summary>
public interface IDialogService
{
    Task<string?> SelectManifestAsync();
    Task<bool> ConfirmDiscardChangesAsync();
    Task ShowMessageAsync(string title, string message);
    Task<bool> ConfirmAsync(string title, string message);
}

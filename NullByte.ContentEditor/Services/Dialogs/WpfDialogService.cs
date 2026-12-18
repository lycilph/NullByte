using System.Windows;

namespace NullByte.ContentEditor.Services.Dialogs;

/// <summary>WPF implementation of the editor dialog boundary.</summary>
public sealed class WpfDialogService : IDialogService
{
    public Task ShowMessageAsync(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        return Task.CompletedTask;
    }

    public Task<bool> ConfirmAsync(string title, string message) =>
        Task.FromResult(MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes);
}
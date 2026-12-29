using System.Windows;

namespace NullByte.Presentation.Editor;

public sealed class WpfEditorDialogs : IEditorDialogs
{
    public Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmLabel,
        string cancelLabel,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromResult(false);
        var result = MessageBox.Show(
            message,
            title,
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning,
            MessageBoxResult.Cancel);
        return Task.FromResult(result == MessageBoxResult.OK);
    }

    public Task ShowInformationAsync(
        string title,
        string message,
        CancellationToken cancellationToken = default)
    {
        if (!cancellationToken.IsCancellationRequested)
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        return Task.CompletedTask;
    }
}

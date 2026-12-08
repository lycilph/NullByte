using System.Windows;
using MahApps.Metro.Controls.Dialogs;

namespace NullByte.Services;

public sealed class WpfUserDialogService(IDialogCoordinator dialogCoordinator) : IUserDialogService
{
    public bool Confirm(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public Task ShowInformationAsync(object context, string title, string message) =>
        dialogCoordinator.ShowMessageAsync(context, title, message, MessageDialogStyle.Affirmative);

    public void ShowError(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
}

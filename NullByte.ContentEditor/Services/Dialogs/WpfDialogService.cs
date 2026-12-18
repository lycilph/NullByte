using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;

namespace NullByte.ContentEditor.Services.Dialogs;

/// <summary>WPF implementation of the editor dialog boundary.</summary>
public sealed class WpfDialogService : IDialogService
{
    public Task<string?> SelectManifestAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open Content Package",
            Filter = "Content package manifest (manifest.json)|manifest.json",
            FileName = "manifest.json",
            CheckFileExists = true,
            CheckPathExists = true,
            Multiselect = false
        };

        return Task.FromResult(dialog.ShowDialog() == true ? dialog.FileName : null);
    }

    public Task<bool> ConfirmDiscardChangesAsync()
    {
        var dialog = new Window
        {
            Title = "Unsaved content changes",
            Width = 430,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Application.Current.MainWindow,
            ShowInTaskbar = false,
            Content = CreateDiscardConfirmationContent()
        };

        return Task.FromResult(dialog.ShowDialog() == true);
    }

    public Task ShowMessageAsync(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        return Task.CompletedTask;
    }

    public Task<bool> ConfirmAsync(string title, string message) =>
        Task.FromResult(MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes);

    private static UIElement CreateDiscardConfirmationContent()
    {
        var panel = new StackPanel { Margin = new Thickness(22) };
        panel.Children.Add(new TextBlock
        {
            Text = "The current content package has unsaved draft changes. If the selected package opens successfully, these drafts will be discarded.",
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 370,
            Margin = new Thickness(0, 0, 0, 22)
        });

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var discard = new Button
        {
            Content = "Discard Changes and Open",
            MinWidth = 170,
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 0, 8, 0),
            IsDefault = true
        };
        var cancel = new Button
        {
            Content = "Cancel",
            MinWidth = 80,
            Padding = new Thickness(10, 6, 10, 6),
            IsCancel = true
        };
        discard.Click += (_, _) =>
        {
            if (Window.GetWindow(panel) is { } window)
                window.DialogResult = true;
        };
        buttons.Children.Add(discard);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        return panel;
    }
}

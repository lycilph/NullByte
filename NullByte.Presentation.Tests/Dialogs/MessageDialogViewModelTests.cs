

using NullByte.Presentation.Shared.Dialogs;

namespace NullByte.Presentation.Tests.Dialogs;

public sealed class MessageDialogViewModelTests
{
    [Fact]
    public void Constructor_InformationKind_UsesInformationHeaderAndDefaults()
    {
        var dialog = new MessageDialogViewModel(
            "Notice",
            "Message",
            DialogMessageKind.Information);

        Assert.Equal("NULLBYTE  //  SYSTEM MESSAGE", dialog.Header);
        Assert.Equal("ACKNOWLEDGE", dialog.ConfirmLabel);
        Assert.Equal("NO", dialog.CancelLabel);
        Assert.False(dialog.IsConfirmation);
    }

    [Fact]
    public void Constructor_ErrorKind_UsesErrorHeader()
    {
        var dialog = new MessageDialogViewModel(
            "Failed",
            "Message",
            DialogMessageKind.Error);

        Assert.Equal("NULLBYTE  //  SYSTEM ERROR", dialog.Header);
    }

    [Fact]
    public void Constructor_ConfirmationKind_UsesConfirmationHeaderAndDefaultLabels()
    {
        var dialog = new MessageDialogViewModel(
            "Confirm",
            "Message",
            DialogMessageKind.Confirmation);

        Assert.Equal("NULLBYTE  //  CONFIRM ACTION", dialog.Header);
        Assert.Equal("YES", dialog.ConfirmLabel);
        Assert.Equal("NO", dialog.CancelLabel);
        Assert.True(dialog.IsConfirmation);
    }

    [Fact]
    public async Task ConfirmCommand_Executed_CompletesWithTrue()
    {
        var dialog = new MessageDialogViewModel(
            "Confirm",
            "Message",
            DialogMessageKind.Confirmation);

        dialog.ConfirmCommand.Execute(null);

        Assert.True(await dialog.Completion);
    }

    [Fact]
    public async Task CancelCommand_Executed_CompletesWithFalse()
    {
        var dialog = new MessageDialogViewModel(
            "Confirm",
            "Message",
            DialogMessageKind.Confirmation);

        dialog.CancelCommand.Execute(null);

        Assert.False(await dialog.Completion);
    }

    [Fact]
    public async Task Cancel_CalledAfterConfirmation_KeepsFirstResult()
    {
        var dialog = new MessageDialogViewModel(
            "Confirm",
            "Message",
            DialogMessageKind.Confirmation);
        dialog.ConfirmCommand.Execute(null);

        dialog.Cancel();

        Assert.True(await dialog.Completion);
    }
}

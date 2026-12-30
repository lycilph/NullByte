using NullByte.Core.Gameplay;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Shared.Dialogs;

namespace NullByte.Presentation.Tests.Dialogs;

public sealed class DialogServiceExtensionsTests
{
    [Fact]
    public async Task ConfirmAsync_Called_BuildsConfirmationDialogWithLabelsAndReturnsResult()
    {
        var dialogs = new FakeDialogService();
        dialogs.Results.Enqueue(true);

        var result = await dialogs.ConfirmAsync(
            "Close unsaved document",
            "Discard unsaved changes?",
            "Discard",
            "Cancel",
            TestContext.Current.CancellationToken);

        Assert.True(result);
        var dialog = Assert.IsType<MessageDialogViewModel>(dialogs.LastDialog);
        Assert.Equal("Close unsaved document", dialog.Title);
        Assert.Equal("Discard unsaved changes?", dialog.Message);
        Assert.Equal(DialogMessageKind.Confirmation, dialog.Kind);
        Assert.Equal("Discard", dialog.ConfirmLabel);
        Assert.Equal("Cancel", dialog.CancelLabel);
    }

    [Fact]
    public async Task ShowInformationAsync_Called_BuildsInformationDialog()
    {
        var dialogs = new FakeDialogService();

        await dialogs.ShowInformationAsync(
            "Editor shortcuts",
            "Ctrl+S  Save",
            TestContext.Current.CancellationToken);

        var dialog = Assert.IsType<MessageDialogViewModel>(dialogs.LastDialog);
        Assert.Equal("Editor shortcuts", dialog.Title);
        Assert.Equal("Ctrl+S  Save", dialog.Message);
        Assert.Equal(DialogMessageKind.Information, dialog.Kind);
    }

    [Fact]
    public async Task SelectNewGameModeAsync_Called_BuildsNewGameDialogAndReturnsChoice()
    {
        var dialogs = new FakeDialogService();
        dialogs.NewGameModes.Enqueue(GameMode.Freeplay);

        var result = await dialogs.SelectNewGameModeAsync(
            "Start new game",
            "Your current game progress and autosave will be replaced. Manual save slots will be kept.",
            TestContext.Current.CancellationToken);

        Assert.Equal(GameMode.Freeplay, result);
        var dialog = Assert.IsType<NewGameDialogViewModel>(dialogs.LastDialog);
        Assert.Equal("Start new game", dialog.Title);
        Assert.Equal(
            "Your current game progress and autosave will be replaced. Manual save slots will be kept.",
            dialog.Message);
    }
}

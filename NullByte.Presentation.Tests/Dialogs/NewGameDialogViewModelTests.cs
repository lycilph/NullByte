using NullByte.Core.Gameplay;
using NullByte.Presentation.Shared.Dialogs;

namespace NullByte.Presentation.Tests.Dialogs;

public sealed class NewGameDialogViewModelTests
{
    [Fact]
    public void Constructor_Called_DefaultsToTutorialWithOldDialogCopy()
    {
        var dialog = new NewGameDialogViewModel("Start new game", "Warning message");

        Assert.Equal(700, dialog.Width);
        Assert.Equal("Start new game", dialog.Title);
        Assert.Equal("Warning message", dialog.Message);
        Assert.Equal("NULLBYTE  //  NEW GAME", dialog.Header);
        Assert.Equal("CANCEL", dialog.CancelLabel);
        Assert.Equal("START GAME", dialog.ConfirmLabel);
        Assert.Equal(GameMode.Tutorial, dialog.SelectedMode);
        Assert.True(dialog.IsTutorialSelected);
        Assert.False(dialog.IsFreeplaySelected);
    }

    [Fact]
    public async Task ConfirmCommand_DefaultSelection_CompletesWithTutorial()
    {
        var dialog = new NewGameDialogViewModel("Start new game", "Warning message");

        dialog.ConfirmCommand.Execute(null);

        Assert.Equal(GameMode.Tutorial, await dialog.Completion);
    }

    [Fact]
    public async Task FreeplaySelection_ThenConfirm_CompletesWithFreeplay()
    {
        var dialog = new NewGameDialogViewModel("Start new game", "Warning message");

        dialog.IsFreeplaySelected = true;
        dialog.ConfirmCommand.Execute(null);

        Assert.False(dialog.IsTutorialSelected);
        Assert.True(dialog.IsFreeplaySelected);
        Assert.Equal(GameMode.Freeplay, dialog.SelectedMode);
        Assert.Equal(GameMode.Freeplay, await dialog.Completion);
    }

    [Fact]
    public async Task CancelCommand_Executed_CompletesWithNull()
    {
        var dialog = new NewGameDialogViewModel("Start new game", "Warning message");

        dialog.CancelCommand.Execute(null);

        Assert.Null(await dialog.Completion);
    }
}

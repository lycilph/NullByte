using NullByte.Services;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class EditorViewModelTests
{
    [Fact]
    public void Text_WhenChangedFromSavedContent_MarksDocumentDirty()
    {
        var viewModel = CreateViewModel();

        viewModel.SetDocument("notes.txt", "original");
        viewModel.Text = "changed";

        Assert.True(viewModel.IsDirty);
        Assert.Equal("notes.txt *", viewModel.DocumentDisplayName);
    }

    [Fact]
    public void Text_WhenRestoredToSavedContent_MarksDocumentClean()
    {
        var viewModel = CreateViewModel();

        viewModel.SetDocument("notes.txt", "original");
        viewModel.Text = "changed";
        viewModel.Text = "original";

        Assert.False(viewModel.IsDirty);
        Assert.Equal("notes.txt", viewModel.DocumentDisplayName);
    }

    [Fact]
    public void MarkSaved_WhenDocumentIsDirty_ResetsDirtyState()
    {
        var viewModel = CreateViewModel();
        viewModel.SetDocument("notes.txt", "original");
        viewModel.Text = "changed";

        viewModel.MarkSaved();

        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void FindNextCommand_WhenSearchTextIsAvailable_RaisesSearchRequest()
    {
        var viewModel = CreateViewModel();
        var requestedAction = (EditorSearchAction?)null;
        viewModel.SearchRequested += action => requestedAction = action;
        viewModel.FindText = "needle";

        viewModel.FindNextCommand.Execute(null);

        Assert.Equal(EditorSearchAction.FindNext, requestedAction);
    }

    [Fact]
    public void UndoCommand_WhenUndoIsAvailable_RaisesUndoRequest()
    {
        var viewModel = CreateViewModel();
        var requested = false;
        viewModel.UndoRequested += () => requested = true;
        viewModel.UpdateUndoState(canUndo: true, canRedo: false);

        viewModel.UndoCommand.Execute(null);

        Assert.True(requested);
    }

    [Fact]
    public async Task NewDocumentCommand_WhenDocumentIsDirtyAndDiscardIsDeclined_KeepsCurrentDocument()
    {
        var dialogs = new FakeUserDialogService(confirmResult: false);
        var viewModel = new EditorViewModel(dialogs);
        viewModel.SetDocument("notes.txt", "content");
        viewModel.Text = "modified";

        await viewModel.NewDocumentCommand.ExecuteAsync(null);

        Assert.Equal("notes.txt", viewModel.DocumentName);
        Assert.Equal("modified", viewModel.Text);
        Assert.True(viewModel.IsDirty);
    }

    [Fact]
    public async Task NewDocumentCommand_WhenDocumentIsDirtyAndDiscardIsConfirmed_CreatesCleanDocument()
    {
        var dialogs = new FakeUserDialogService(confirmResult: true);
        var viewModel = new EditorViewModel(dialogs);
        viewModel.SetDocument("notes.txt", "content");
        viewModel.Text = "modified";

        await viewModel.NewDocumentCommand.ExecuteAsync(null);

        Assert.Equal("Untitled", viewModel.DocumentName);
        Assert.Empty(viewModel.Text);
        Assert.False(viewModel.IsDirty);
    }

    private static EditorViewModel CreateViewModel() => new(new FakeUserDialogService(true));

    private sealed class FakeUserDialogService(bool confirmResult) : IUserDialogService
    {
        public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(confirmResult);
        public Task ShowInformationAsync(string title, string message) => Task.CompletedTask;
        public Task ShowErrorAsync(string title, string message) => Task.CompletedTask;
    }
}

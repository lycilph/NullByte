using NullByte.ContentEditor.ViewModels.Publish;

namespace NullByte.ContentEditor.Tests.ViewModels.Publish;

public sealed class PublishViewModelTests
{
    [Fact]
    public void Constructor_WithoutContentSession_PublishIsUnavailable()
    {
        var viewModel = new PublishViewModel();

        Assert.False(viewModel.HasChanges);
        Assert.Equal(0, viewModel.DirtyFileCount);
        Assert.False(viewModel.PublishCommand.CanExecute(null));
        Assert.Empty(viewModel.Results);
    }

    [Fact]
    public void Constructor_WithoutContentSession_ExplainsPublishScope()
    {
        var viewModel = new PublishViewModel();

        Assert.Contains("only dirty source files", viewModel.PublishSummary);
        Assert.Contains("errors", viewModel.PublishSummary);
    }
}

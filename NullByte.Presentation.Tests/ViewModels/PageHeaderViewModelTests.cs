using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class PageHeaderViewModelTests
{
    [Fact]
    public void Constructor_WithBackCommand_ExposesSharedHeaderTextAndCommand()
    {
        var command = new RelayCommand(() => { });

        var header = new PageHeaderViewModel("System", command);

        Assert.Equal("System", header.Title);
        Assert.Same(command, header.BackCommand);
        Assert.Equal("Back", header.BackText);
        Assert.Equal("Return to previous page", header.BackToolTip);
    }

    [Fact]
    public void Constructor_WithoutBackCommand_LeavesCommandUnset()
    {
        var header = new PageHeaderViewModel("Network Map");

        Assert.Equal("Network Map", header.Title);
        Assert.Null(header.BackCommand);
    }
}

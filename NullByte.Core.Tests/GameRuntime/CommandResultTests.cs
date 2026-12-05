using NullByte.Core.GameRuntime;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class CommandResultTests
{
    [Fact]
    public void Success_Value_CreatesSuccessfulResult()
    {
        var result = CommandResult<int>.Success(42);

        Assert.Equal(CommandResultStatus.Succeeded, result.Status);
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
        Assert.Null(result.Code);
        Assert.Null(result.Message);
    }

    [Fact]
    public void Rejected_Reason_CreatesRejectedResult()
    {
        var result = CommandResult<int>.Rejected("insufficient-money", "Not enough money.");

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.False(result.IsSuccess);
        Assert.Equal("insufficient-money", result.Code);
        Assert.Equal("Not enough money.", result.Message);
        Assert.Equal(0, result.Value);
    }

    [Fact]
    public void Failed_Reason_CreatesFailedResult()
    {
        var result = CommandResult<int>.Failed("handler-failed", "The command could not be completed.");

        Assert.Equal(CommandResultStatus.Failed, result.Status);
        Assert.False(result.IsSuccess);
        Assert.Equal("handler-failed", result.Code);
        Assert.Equal("The command could not be completed.", result.Message);
        Assert.Equal(0, result.Value);
    }

    [Theory]
    [InlineData("", "message")]
    [InlineData("code", "")]
    [InlineData(" ", "message")]
    [InlineData("code", " ")]
    public void Rejected_EmptyReason_Throws(string code, string message)
    {
        Assert.Throws<ArgumentException>(() => CommandResult<int>.Rejected(code, message));
    }
}

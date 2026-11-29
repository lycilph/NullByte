using NullByte.Editor.Tests.Infrastructure;
using static NullByte.Editor.Tests.Infrastructure.EditorResponse;

namespace NullByte.Editor.Tests;

/// <summary>The request and response envelope: ids, malformed requests and a game that is not there.</summary>
public sealed class EditorFileServiceProtocolTests
{
    [Fact]
    public async Task HandleAsync_EchoesTheRequestId()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendRawAsync("""{"id":7,"op":"stat","path":"/home"}""");

        Assert.Null(Code(response));
        Assert.Equal(7, response["id"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("null")]
    public async Task HandleAsync_WithAMessageThatIsNotAJsonObject_ReturnsBadRequestWithoutAnId(string message)
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendRawAsync(message);

        Assert.Equal("BadRequest", Code(response));
        Assert.Null(response["id"]);
    }

    [Fact]
    public async Task HandleAsync_WithoutAnOperation_ReturnsBadRequestForThatId()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendRawAsync("""{"id":3,"path":"/home"}""");

        Assert.Equal("BadRequest", Code(response));
        Assert.Equal("Missing 'op'.", Message(response));
        Assert.Equal(3, response["id"]!.GetValue<int>());
    }

    [Fact]
    public async Task HandleAsync_WithoutAPath_ReturnsBadRequest()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendRawAsync("""{"id":1,"op":"stat"}""");

        Assert.Equal("BadRequest", Code(response));
        Assert.Equal("Missing 'path'.", Message(response));
    }

    [Fact]
    public async Task HandleAsync_WithAnUnknownOperation_ReturnsBadRequest()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendAsync("frobnicate", "/home");

        Assert.Equal("BadRequest", Code(response));
        Assert.Equal("Unknown operation 'frobnicate'.", Message(response));
    }

    [Fact]
    public async Task HandleAsync_WhenTheGameThreadIsNotRunning_ReturnsUnavailableForFileOperations()
    {
        var editor = EditorTestSetup.CreateHarness(gameRunning: false);

        await AssertUnavailableAsync(editor);
    }

    [Fact]
    public async Task HandleAsync_WhenThereIsNoGame_ReturnsUnavailableForFileOperations()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.BackendAvailable = false;

        await AssertUnavailableAsync(editor);
    }

    private static async Task AssertUnavailableAsync(EditorHarness editor)
    {
        foreach (var op in new[] { "stat", "readDirectory", "readFile" })
        {
            var response = await editor.SendAsync(op, "/home");

            Assert.Equal("Unavailable", Code(response));
            Assert.Equal("No game is running.", Message(response));
        }
    }

    [Fact]
    public async Task HandleAsync_WhenNoGameIsRunning_StillAnswersLanguageRequests()
    {
        var editor = EditorTestSetup.CreateHarness(gameRunning: false);

        var response = await editor.SendAsync("diagnose", "/home/test.cx", ("content", "var x = 1;"));

        Assert.Null(Code(response));
    }
}

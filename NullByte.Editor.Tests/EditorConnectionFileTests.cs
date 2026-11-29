using System.Text.Json;
using NullByte.Editor.Tests.Infrastructure;

namespace NullByte.Editor.Tests;

/// <summary>The file that tells the VS Code extension where the game listens.</summary>
public sealed class EditorConnectionFileTests : IDisposable
{
    private readonly TemporaryDirectory directory = new();

    public void Dispose() => directory.Dispose();

    [Fact]
    public void DefaultPath_IsInsideTheUsersProfile()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        Assert.Equal(Path.Combine(profile, ".nullbyte", "editor.json"), EditorConnectionFile.DefaultPath);
    }

    [Fact]
    public void Write_CreatesTheDirectoryAndWritesTheUrlTheTokenAndTheProcessId()
    {
        var path = directory.GetPath(Path.Combine("nested", "editor.json"));

        EditorConnectionFile.Write(path, "ws://127.0.0.1:1234/ws", "secret");

        using var document = JsonDocument.Parse(File.ReadAllText(path));

        Assert.Equal("ws://127.0.0.1:1234/ws", document.RootElement.GetProperty("url").GetString());
        Assert.Equal("secret", document.RootElement.GetProperty("token").GetString());
        Assert.Equal(Environment.ProcessId, document.RootElement.GetProperty("pid").GetInt32());
    }

    [Fact]
    public void Write_ReplacesAnExistingFileAndLeavesNoTemporaryFileBehind()
    {
        var path = directory.GetPath("editor.json");

        EditorConnectionFile.Write(path, "ws://one", "first");
        EditorConnectionFile.Write(path, "ws://two", "second");

        using var document = JsonDocument.Parse(File.ReadAllText(path));

        Assert.Equal("second", document.RootElement.GetProperty("token").GetString());
        Assert.Equal([path], Directory.GetFiles(directory.Path));
    }

    [Fact]
    public void RemoveIfOwned_WithTheMatchingToken_DeletesTheFile()
    {
        var path = directory.GetPath("editor.json");
        EditorConnectionFile.Write(path, "ws://one", "mine");

        EditorConnectionFile.RemoveIfOwned(path, "mine");

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void RemoveIfOwned_WhenAnotherInstanceReplacedTheFile_KeepsIt()
    {
        var path = directory.GetPath("editor.json");
        EditorConnectionFile.Write(path, "ws://one", "theirs");

        EditorConnectionFile.RemoveIfOwned(path, "mine");

        Assert.True(File.Exists(path));
    }

    [Fact]
    public void RemoveIfOwned_WithAMissingFile_DoesNotThrow()
    {
        var exception = Record.Exception(() => EditorConnectionFile.RemoveIfOwned(directory.GetPath("nope.json"), "mine"));

        Assert.Null(exception);
    }

    [Fact]
    public void RemoveIfOwned_WithAFileThatIsNotJson_DoesNotThrowAndKeepsIt()
    {
        var path = directory.GetPath("editor.json");
        File.WriteAllText(path, "this is not json");

        var exception = Record.Exception(() => EditorConnectionFile.RemoveIfOwned(path, "mine"));

        Assert.Null(exception);
        Assert.True(File.Exists(path));
    }
}

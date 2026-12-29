using NullByte.Presentation.Content;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace NullByte.Presentation.Tests.Infrastructure;

internal sealed class TemporaryContent : IDisposable
{
    private readonly TemporaryDirectory directory = new();

    public TemporaryContent()
    {
        CopyDirectory(ContentLoader.DefaultDirectory, directory.Path);
    }

    public string Path => directory.Path;

    public string FilePath(string relativePath) => System.IO.Path.Combine(directory.Path, relativePath);

    public void DeleteFile(string relativePath) => File.Delete(FilePath(relativePath));

    public void WriteFile(string relativePath, string content)
    {
        var path = FilePath(relativePath);
        var parent = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);
        File.WriteAllText(path, content);
    }

    public void EditJson(string relativePath, Action<JsonObject> edit)
    {
        var path = FilePath(relativePath);
        var json = JsonNode.Parse(
            File.ReadAllText(path),
            documentOptions: new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip
            })?.AsObject()
            ?? throw new InvalidDataException($"'{relativePath}' is not a JSON object.");
        edit(json);
        File.WriteAllText(path, json.ToJsonString());
    }

    public void Dispose() => directory.Dispose();

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
            File.Copy(file, System.IO.Path.Combine(destination, System.IO.Path.GetFileName(file)));
        foreach (var child in Directory.EnumerateDirectories(source))
            CopyDirectory(child, System.IO.Path.Combine(destination, System.IO.Path.GetFileName(child)));
    }
}

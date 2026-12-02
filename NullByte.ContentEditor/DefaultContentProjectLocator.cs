using System.IO;
namespace NullByte.ContentEditor;

public static class DefaultContentProjectLocator
{
    public static string? FindDefaultProjectDirectory(string applicationBaseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationBaseDirectory);

        var applicationDirectory = new DirectoryInfo(Path.GetFullPath(applicationBaseDirectory));
        for (var directory = applicationDirectory; directory is not null; directory = directory.Parent)
        {
            var sourceContentDirectory = Path.Combine(directory.FullName, "NullByte.Content");
            if (File.Exists(Path.Combine(sourceContentDirectory, "content.json")))
                return sourceContentDirectory;
        }

        var deployedContentDirectory = Path.Combine(applicationDirectory.FullName, "Content");
        return File.Exists(Path.Combine(deployedContentDirectory, "content.json"))
            ? deployedContentDirectory
            : null;
    }
}
namespace NullByte.ContentEditor.Tests;

public sealed class DefaultContentProjectLocatorTests
{
    [Fact]
    public void FindDefaultProjectDirectory_PrefersRepositoryContentOverOutputCopy()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-content-{Guid.NewGuid():N}");
        var appBase = Path.Combine(root, "NullByte.ContentEditor", "bin", "Debug");
        var source = Path.Combine(root, "NullByte.Content");
        var output = Path.Combine(appBase, "Content");
        Directory.CreateDirectory(appBase);
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(source, "content.json"), "{}");
        File.WriteAllText(Path.Combine(output, "content.json"), "{}");

        try
        {
            Assert.Equal(source, DefaultContentProjectLocator.FindDefaultProjectDirectory(appBase));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void FindDefaultProjectDirectory_FallsBackToDeployedContent()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-content-{Guid.NewGuid():N}");
        var output = Path.Combine(root, "Content");
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "content.json"), "{}");

        try
        {
            Assert.Equal(output, DefaultContentProjectLocator.FindDefaultProjectDirectory(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void FindDefaultProjectDirectory_ReturnsNullWhenNoContentProjectExists()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-content-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            Assert.Null(DefaultContentProjectLocator.FindDefaultProjectDirectory(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
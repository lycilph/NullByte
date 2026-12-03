using System.Reflection;

namespace NullByte.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void Architectural_projects_have_no_project_references()
    {
        var projectPaths = new[]
        {
            "NullByte.Domain/NullByte.Domain.csproj",
            "NullByte.Content/NullByte.Content.csproj",
            "NullByte.ScriptApi/NullByte.ScriptApi.csproj"
        };

        foreach (var path in projectPaths)
        {
            var content = File.ReadAllText(FindRepositoryFile(path));
            Assert.DoesNotContain("<ProjectReference", content, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static string FindRepositoryFile(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(candidate))
                return candidate;

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Could not locate repository file '{relativePath}'.");
    }
}

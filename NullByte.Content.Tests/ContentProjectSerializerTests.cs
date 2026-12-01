using NullByte.Content;

namespace NullByte.Content.Tests;

public sealed class ContentProjectSerializerTests
{
    [Fact]
    public void Load_ReadsProjectAndNarrativeDefinitions()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-content-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "narrative"));

        try
        {
            File.WriteAllText(Path.Combine(root, "content.json"),
                """{"formatVersion":1,"narrative":{"discoveries":"narrative/discoveries.json"}}""");
            File.WriteAllText(Path.Combine(root, "narrative", "discoveries.json"),
                """{"discoveries":[{"id":"test","hostname":"home","path":"test.log","requirement":"optional"}]}""");

            var project = ContentProjectSerializer.Load(root);

            Assert.Equal(1, project.FormatVersion);
            Assert.Equal("narrative/discoveries.json", project.Narrative.Discoveries);
            Assert.Single(project.GetNarrativeDefinition()!.Discoveries);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Load_RejectsPathsOutsideProject()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-content-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            File.WriteAllText(Path.Combine(root, "content.json"),
                """{"formatVersion":1,"narrative":{"discoveries":"../discoveries.json"}}""");

            Assert.Throws<InvalidDataException>(() => ContentProjectSerializer.Load(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}

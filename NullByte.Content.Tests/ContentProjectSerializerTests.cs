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
            Assert.Single(project.NarrativeDefinition.Discoveries);
            Assert.Null(project.NetworkDefinition);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void LoadAndSave_RoundTripsNetworkDefinition()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-content-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "narrative"));
        Directory.CreateDirectory(Path.Combine(root, "network"));

        try
        {
            File.WriteAllText(Path.Combine(root, "content.json"),
                """{"formatVersion":1,"narrative":{"discoveries":"narrative/discoveries.json"},"network":{"definition":"network/network.json"}}""");
            File.WriteAllText(Path.Combine(root, "narrative", "discoveries.json"),
                """{"discoveries":[]}""");
            File.WriteAllText(Path.Combine(root, "network", "network.json"),
                """{"servers":[{"hostname":"home","maximumMoney":1000,"startingMoney":1000,"baseDifficulty":1,"minimumSecurity":1,"startingSecurity":1,"requiredHackingLevel":1,"growthParameter":1,"maximumRam":8,"hasRootAccess":true}],"connections":[]}""");

            var project = ContentProjectSerializer.Load(root);
            Assert.NotNull(project.NetworkDefinition);
            Assert.Single(project.NetworkDefinition.Servers);

            project.NetworkDefinition.Servers[0].MaximumRam = 16;
            ContentProjectSerializer.Save(root, project);

            var reloaded = ContentProjectSerializer.Load(root);
            Assert.Equal(16, Assert.Single(reloaded.NetworkDefinition!.Servers).MaximumRam);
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

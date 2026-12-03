using NullByte.Content;

namespace NullByte.Content.Tests;

public sealed class ContentProjectSerializerTests
{
    [Fact]
    public void Load_ReadsProjectAndNarrativeDefinitions()
    {
        var root = CreateProjectDirectory();

        try
        {
            WriteBaseProject(root);

            var project = ContentProjectSerializer.Load(root);

            Assert.Equal(1, project.FormatVersion);
            Assert.Equal("narrative/discoveries.json", project.Narrative.Discoveries);
            Assert.Single(project.NarrativeDefinition.Discoveries);
            Assert.Empty(project.NarrativeEventsDefinition.Events);
            Assert.Null(project.NetworkDefinition);
            Assert.Null(project.ProgressionDefinition);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void LoadAndSave_RoundTripsNetworkDefinition()
    {
        var root = CreateProjectDirectory();
        Directory.CreateDirectory(Path.Combine(root, "network"));

        try
        {
            WriteBaseProject(root, """
                ,"network":{"definition":"network/network.json"}
                """);
            File.WriteAllText(Path.Combine(root, "network", "network.json"),
                """{"servers":[{"hostname":"home","maximumMoney":1000,"startingMoney":1000,"baseDifficulty":1,"minimumSecurity":1,"startingSecurity":1,"requiredHackingLevel":1,"growthParameter":1,"maximumRam":8,"hasRootAccess":true,"ports":["ssh","http"],"requiredPorts":1}],"connections":[]}""");

            var project = ContentProjectSerializer.Load(root);
            Assert.NotNull(project.NetworkDefinition);
            Assert.Single(project.NetworkDefinition.Servers);
            Assert.Equal(new[] { "ssh", "http" }, project.NetworkDefinition.Servers[0].Ports);
            Assert.Equal(1, project.NetworkDefinition.Servers[0].RequiredPorts);

            project.NetworkDefinition.Servers[0].MaximumRam = 16;
            ContentProjectSerializer.Save(root, project);

            var reloaded = ContentProjectSerializer.Load(root);
            var server = Assert.Single(reloaded.NetworkDefinition!.Servers);
            Assert.Equal(16, server.MaximumRam);
            Assert.Equal(new[] { "ssh", "http" }, server.Ports);
            Assert.Equal(1, server.RequiredPorts);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void LoadAndSave_RoundTripsProgressionDefinition()
    {
        var root = CreateProjectDirectory();
        Directory.CreateDirectory(Path.Combine(root, "progression"));

        try
        {
            WriteBaseProject(root, """
                ,"progression":{"definition":"progression/progression.json"}
                """);
            File.WriteAllText(Path.Combine(root, "progression", "progression.json"), ValidProgressionJson);

            var project = ContentProjectSerializer.Load(root);
            var progression = Assert.IsType<ProgressionContentDefinition>(project.ProgressionDefinition);
            Assert.Single(progression.Capabilities);
            Assert.Single(progression.Milestones);
            Assert.Single(progression.Programs);
            Assert.Single(progression.Systems);
            Assert.Equal(2, progression.Relationships.Count);

            progression.Capabilities[0].Name = "Updated capability";
            ContentProjectSerializer.Save(root, project);

            var reloaded = ContentProjectSerializer.Load(root);
            Assert.Equal("Updated capability", Assert.Single(reloaded.ProgressionDefinition!.Capabilities).Name);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Load_RejectsProgressionPathOutsideProject()
    {
        var root = CreateProjectDirectory();

        try
        {
            WriteBaseProject(root, """
                ,"progression":{"definition":"../progression.json"}
                """);

            Assert.Throws<InvalidDataException>(() => ContentProjectSerializer.Load(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Load_RejectsProgressionRelationshipsToUnknownNodes()
    {
        var root = CreateProjectDirectory();
        Directory.CreateDirectory(Path.Combine(root, "progression"));

        try
        {
            WriteBaseProject(root, """
                ,"progression":{"definition":"progression/progression.json"}
                """);
            File.WriteAllText(Path.Combine(root, "progression", "progression.json"), """
                {
                  "capabilities":[{"id":"known","name":"Known"}],
                  "relationships":[{"from":"missing","to":"known","kind":"grants"}]
                }
                """);

            var exception = Assert.Throws<InvalidDataException>(() => ContentProjectSerializer.Load(root));
            Assert.Contains("unknown source 'missing'", exception.Message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Load_RejectsDuplicateProgressionNodeIdsAcrossTypes()
    {
        var root = CreateProjectDirectory();
        Directory.CreateDirectory(Path.Combine(root, "progression"));

        try
        {
            WriteBaseProject(root, """
                ,"progression":{"definition":"progression/progression.json"}
                """);
            File.WriteAllText(Path.Combine(root, "progression", "progression.json"), """
                {
                  "capabilities":[{"id":"same","name":"Capability"}],
                  "systems":[{"id":"same","name":"System"}]
                }
                """);

            var exception = Assert.Throws<InvalidDataException>(() => ContentProjectSerializer.Load(root));
            Assert.Contains("Duplicate progression node ID 'same'", exception.Message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Load_RejectsInvalidRelationshipTypeForNodeKinds()
    {
        var root = CreateProjectDirectory();
        Directory.CreateDirectory(Path.Combine(root, "progression"));

        try
        {
            WriteBaseProject(root, """
                ,"progression":{"definition":"progression/progression.json"}
                """);
            File.WriteAllText(Path.Combine(root, "progression", "progression.json"), """
                {
                  "capabilities":[{"id":"capability","name":"Capability"}],
                  "milestones":[{"id":"milestone","name":"Milestone","gameplayEventId":"event","narrativeEntryId":"entry"}],
                  "relationships":[{"from":"capability","to":"milestone","kind":"grants"}]
                }
                """);

            var exception = Assert.Throws<InvalidDataException>(() => ContentProjectSerializer.Load(root));
            Assert.Contains("Invalid Grants relationship", exception.Message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Load_RejectsPathsOutsideProject()
    {
        var root = CreateProjectDirectory();

        try
        {
            WriteBaseProject(root, discoveriesPath: "../discoveries.json");

            Assert.Throws<InvalidDataException>(() => ContentProjectSerializer.Load(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static string CreateProjectDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-content-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "narrative"));
        return root;
    }

    private static void WriteBaseProject(string root, string additionalProperties = "", string discoveriesPath = "narrative/discoveries.json")
    {
        File.WriteAllText(Path.Combine(root, "content.json"),
            $$"""{"formatVersion":1,"narrative":{"discoveries":"{{discoveriesPath}}","events":"narrative/events.json"}{{additionalProperties}}}""");
        File.WriteAllText(Path.Combine(root, "narrative", "discoveries.json"),
            """{"discoveries":[{"id":"test","hostname":"home","path":"test.log","requirement":"optional"}]}""");
        File.WriteAllText(Path.Combine(root, "narrative", "events.json"), """{"events":[]}""");
    }

    private const string ValidProgressionJson = """
        {
          "capabilities":[{"id":"capability.one","name":"Capability one","description":"A test capability."}],
          "milestones":[{"id":"milestone.one","name":"Milestone one","gameplayEventId":"test.event","narrativeEntryId":"test.entry","sortOrder":1}],
          "programs":[{"id":"program.one","name":"Program one","description":"A test program.","price":10}],
          "systems":[{"id":"system.one","name":"System one","description":"A test system."}],
          "relationships":[
            {"from":"milestone.one","to":"capability.one","kind":"grants"},
            {"from":"program.one","to":"system.one","kind":"unlocks"}
          ]
        }
        """;
}

using NullByte.Core.Narrative;

namespace NullByte.Core.Tests.Narrative;

public sealed class NarrativeContentLoaderTests
{
    [Fact]
    public void Load_ReadsDiscoveriesFromContentProject()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-content-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "narrative"));

        try
        {
            File.WriteAllText(
                Path.Combine(root, "content.json"),
                """
                {
                  "formatVersion": 1,
                  "narrative": {
                    "discoveries": "narrative/discoveries.json"
                  }
                }
                """);

            File.WriteAllText(
                Path.Combine(root, "narrative", "discoveries.json"),
                """
                {
                  "discoveries": [
                    {
                      "id": "test.discovery",
                      "hostname": "home",
                      "path": "archive/test.log",
                      "requirement": "required",
                      "message": "Test message",
                      "fileContent": "authored file contents"
                    }
                  ]
                }
                """);

            var catalog = new NarrativeContentLoader().Load(root);

            Assert.True(catalog.TryGetDiscovery("HOME", "/archive/test.log", out var discovery));
            Assert.Equal("test.discovery", discovery!.Id);
            Assert.Equal(NarrativeDiscoveryRequirement.Required, discovery.Requirement);
            Assert.Equal("Test message", discovery.Message);
            Assert.Equal("authored file contents", discovery.FileContent);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Load_RejectsUnknownRequirement()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nullbyte-content-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "narrative"));

        try
        {
            File.WriteAllText(
                Path.Combine(root, "content.json"),
                """{"formatVersion":1,"narrative":{"discoveries":"narrative/discoveries.json"}}""");
            File.WriteAllText(
                Path.Combine(root, "narrative", "discoveries.json"),
                """{"discoveries":[{"id":"test","hostname":"home","path":"test.log","requirement":"later"}]}""");

            Assert.Throws<InvalidDataException>(() => new NarrativeContentLoader().Load(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}

using NullByte.Presentation.Content;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;

namespace NullByte.Presentation.Tests.Backchannel;

public sealed class BackchannelContentTests
{
    [Fact]
    public void LoadEmbedded_ContainsOnlyFactionKeysAndNonBlankFields()
    {
        var scripts = ChannelContent.LoadEmbedded();
        var content = new ContentLoader().LoadDefault().Content;
        var factionIds = content.Factions.Select(faction => faction.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.NotEmpty(scripts);
        foreach (var (factionId, script) in scripts)
        {
            Assert.Contains(factionId, factionIds);
            Assert.NotEmpty(script.Handshake);
            Assert.All(script.Handshake, line => Assert.False(string.IsNullOrWhiteSpace(line)));
            Assert.False(string.IsNullOrWhiteSpace(script.WorkPrompt));
        }
    }

    [Fact]
    public void Parse_MalformedOrEmpty_ReturnsEmpty()
    {
        Assert.Empty(ChannelContent.Parse(null));
        Assert.Empty(ChannelContent.Parse("{not json"));
        Assert.Empty(ChannelContent.Parse("""{"ghostline": null, "bad": {"handshake": []}}"""));
    }

    [Fact]
    public void Parse_PartialEntry_ResolvesFieldsIndependently()
    {
        var scripts = ChannelContent.Parse("""{"alpha": {"handshake": ["line"], "workPrompt": ""}}""");

        var resolved = ChannelContent.Resolve(scripts, "alpha");
        Assert.Equal(["line"], resolved.Handshake);
        Assert.Equal(ChannelContent.DefaultWorkPrompt, resolved.WorkPrompt);

        var missing = ChannelContent.Resolve(scripts, "missing");
        Assert.Equal([ChannelContent.DefaultHandshake], missing.Handshake);
        Assert.Equal(ChannelContent.DefaultWorkPrompt, missing.WorkPrompt);
    }
}

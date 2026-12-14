using NullByte.Domain.Facts;

namespace NullByte.Domain.Tests.Facts;

public sealed class GameFactIdsTests
{
    [Fact]
    public void IsKnown_RegisteredFactIds_ReturnsTrue()
    {
        var ids = new[]
        {
            GameFactIds.StatusInspected,
            GameFactIds.HackCompleted,
            GameFactIds.ServersDiscovered,
            GameFactIds.ServerAnalyzed,
            GameFactIds.ServerConnected,
            GameFactIds.RootAccessGained,
            GameFactIds.BackdoorInstalled,
            GameFactIds.CloudServerPurchased,
            GameFactIds.FileRead,
            GameFactIds.FileCreated,
            GameFactIds.BotnetNodePurchased,
            GameFactIds.ActivityStarted,
            GameFactIds.CrimeAttemptResolved,
            GameFactIds.ScriptStarted
        };

        Assert.All(ids, id => Assert.True(GameFactIds.IsKnown(id), id));
    }

    [Fact]
    public void GetPayloadFields_PayloadBearingFactIds_ExposeNonEmptySchemas()
    {
        var ids = new[]
        {
            GameFactIds.HackCompleted,
            GameFactIds.ServersDiscovered,
            GameFactIds.ServerAnalyzed,
            GameFactIds.ServerConnected,
            GameFactIds.RootAccessGained,
            GameFactIds.BackdoorInstalled,
            GameFactIds.CloudServerPurchased,
            GameFactIds.FileRead,
            GameFactIds.FileCreated,
            GameFactIds.BotnetNodePurchased,
            GameFactIds.ActivityStarted,
            GameFactIds.CrimeAttemptResolved,
            GameFactIds.ScriptStarted
        };

        Assert.All(ids, id => Assert.NotEmpty(GameFactPayloadSchemas.GetFields(id)));
    }

    [Fact]
    public void GetPayloadFields_StatusInspected_UsesAnEmptyPayloadSchema()
    {
        Assert.Empty(GameFactPayloadSchemas.GetFields(GameFactIds.StatusInspected));
    }

    [Fact]
    public void GetPayloadFields_ActivityStarted_DeclaresSerializedAndReadableKindFields()
    {
        var fields = GameFactPayloadSchemas.GetFields(GameFactIds.ActivityStarted);

        Assert.Equal("integer", fields["kind"]);
        Assert.Equal("string", fields["kindName"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("hack.unknown")]
    [InlineData("HACK.COMPLETED")]
    public void IsKnown_UnknownOrInvalidIdentifier_ReturnsFalse(string? id)
    {
        Assert.False(GameFactIds.IsKnown(id));
    }
}

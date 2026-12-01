using System.Text.Json.Nodes;

namespace NullByte.Core.Persistence.Migrations;

/// <summary>Adds persistent program ownership. Existing players start with no programs.</summary>
public sealed class V10ToV11Migration : ISaveMigration
{
    public int FromVersion => 10;

    public void Migrate(JsonObject save)
    {
        ArgumentNullException.ThrowIfNull(save);
        var player = save["player"] as JsonObject
            ?? throw new InvalidDataException("The version 10 save has no player state.");
        player["ownedProgramIds"] ??= new JsonArray();
    }
}

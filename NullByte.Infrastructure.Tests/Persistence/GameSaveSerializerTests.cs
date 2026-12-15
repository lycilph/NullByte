using NullByte.Core.Scripting;
using NullByte.Core.Narrative;
using System.Collections.Immutable;
using System.Text.Json.Nodes;

namespace NullByte.Infrastructure.Tests.Persistence;

public sealed class GameSaveSerializerTests
{
    private readonly GameSaveSerializer serializer = new();

    [Fact]
    public void SerializeAndDeserialize_PreservesCompleteSnapshot()
    {
        var homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var remoteId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var createdAt = DateTimeOffset.Parse("2026-12-01T10:15:00+01:00");
        var snapshot = new GameSaveSnapshot(
            createdAt,
            9876.50m,
            TimeSpan.FromTicks(100000000),
            TimeSpan.FromTicks(23456789),
            42, 2.5,
            ImmutableArray.Create(
                new GameSaveServerSnapshot(homeId, "home", 0m, 0m, 1, 1, 8, true),
                new GameSaveServerSnapshot(remoteId, "remote", 125m, 500m, 2, 3.5, 16, false)
                {
                    BaseDifficulty = 20,
                    RequiredHackingLevel = 15,
                    GrowthParameter = 40,
                    HasBackdoor = true,
                    SupportedPorts = ["Ssh", "Ftp"],
                    OpenedPorts = ["Ssh"],
                    RequiredPorts = 2,
                    IsCloudServer = true
                }),
            ImmutableArray.Create(new GameSaveConnectionSnapshot(homeId, remoteId)),
            "nullbyte.default", "1.0.0")
        {
            PlayerSkillExperience = ImmutableDictionary<string, double>.Empty.Add("Hacking", 123.5).Add("Strength", 4),
            PurchasedProgramIds = ["network-map", "brutessh"],
            Files = [new(homeId, "tools/a.txt", "data", createdAt, createdAt.AddMinutes(2))],
            Directories = [new(remoteId, "empty")],
            PlayerWorkingDirectory = "tools",
            HomeServerId = homeId,
            CurrentServerId = remoteId,
            DiscoveredServerIds = [homeId, remoteId],
            BotnetTotalEarned = 987.65,
            BotnetNodes = [new(2, 4, 3), new(1, 1, 1)],
            Activity = new GameSaveActivitySnapshot("Crime", "shoplift", null, null, null, 0, false, "Focused", 2, 100, 1, -10, 2, 1, 1),
            CompanyReputation = ImmutableDictionary<string, double>.Empty.Add("pixelworks", 12.5),
            Employment = ImmutableDictionary<string, GameSaveEmploymentSnapshot>.Empty.Add("pixelworks", new("software", 1)),
            FactionInvited = ["nightwatch"],
            FactionJoined = ["test-lab"],
            FactionReputation = ImmutableDictionary<string, double>.Empty.Add("test-lab", 12.5),
            FactionFavor = ImmutableDictionary<string, double>.Empty.Add("ghostline", 3),
            InstalledAugmentations = ImmutableDictionary<string, int>.Empty.Add("neural-boost", 2),
            QueuedAugmentations = ["test-augmentation"],
            AugmentationInstallCount = 4,
            ProgressionMode = "Tutorial",
            ProgressionRunId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
            CompletedMilestoneIds = ["tutorial.scan"],
            HasResolvedHackAttempt = false,
            CompletedDialogueEntryIds = ["topic.first-contact", "scene.first-contact"],
            CommittedDialogueChoices =
            [
                new GameSaveDialogueChoiceSetSnapshot("topic.first-contact", ["reply.trust", "reply.finish"]),
                new GameSaveDialogueChoiceSetSnapshot("scene.first-contact", ["reply.accept"])
            ],
            PendingDialogueSceneIds = ["scene.pending"],
            PendingNarrativeDeliveries =
            [
                new NarrativeDelivery("permanent:event.alpha", "event.alpha", "act-1", "progression", "Transmission received.", NarrativeDeliveryScope.Permanent, 3)
            ],
            AcknowledgedNarrativeDeliveryIds = ["permanent:event.previous"],
            ScriptProcesses = [new(remoteId, "tools/farm.cx", ["n00dles", "--fast"], 3)
            {
                StorageId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("target", new PersistedScriptValue.TextValue("n00dles"))
                    .Add("count", new PersistedScriptValue.Int32Value(3))
                    .Add("big", new PersistedScriptValue.Int64Value(5000000000L))
                    .Add("whole", new PersistedScriptValue.RealValue(2.0))
                    .Add("ratio", new PersistedScriptValue.RealValue(1.5))
                    .Add("flag", new PersistedScriptValue.BoolValue(true))
                    .Add("nothing", PersistedScriptValue.Null)
                    .Add("items", new PersistedScriptValue.ListValue(
                        [new PersistedScriptValue.TextValue("a"), new PersistedScriptValue.Int32Value(2)]))
                    .Add("nested", new PersistedScriptValue.MapValue(
                        ImmutableDictionary<string, PersistedScriptValue>.Empty
                            .Add("deep", new PersistedScriptValue.RealValue(0.25))))
            }]
        };

        var json = serializer.Serialize(snapshot);
        var restored = serializer.Deserialize(json);

        Assert.Contains("\"formatVersion\": 12", json);
        Assert.Contains("\"id\": \"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa\"", json);
        Assert.Equal(snapshot.GameCreatedAt, restored.GameCreatedAt);
        Assert.Equal(snapshot.PlayerMoney, restored.PlayerMoney);
        Assert.Equal(snapshot.SimulationTime, restored.SimulationTime);
        Assert.Equal(snapshot.AccumulatedTime, restored.AccumulatedTime);
        Assert.Equal(snapshot.SimulationTick, restored.SimulationTick);
        Assert.Equal(snapshot.SpeedMultiplier, restored.SpeedMultiplier);
        Assert.Equal(snapshot.ContentId, restored.ContentId);
        Assert.Equal(snapshot.ContentVersion, restored.ContentVersion);
        Assert.Equal(snapshot.Servers.Select(server => (server.Id, server.Hostname, server.Money, server.MaximumMoney, server.MinimumSecurity, server.Security, server.RamGb, server.HasRootAccess, server.BaseDifficulty, server.RequiredHackingLevel, server.GrowthParameter, server.HasBackdoor, server.RequiredPorts, server.IsCloudServer)),
            restored.Servers.Select(server => (server.Id, server.Hostname, server.Money, server.MaximumMoney, server.MinimumSecurity, server.Security, server.RamGb, server.HasRootAccess, server.BaseDifficulty, server.RequiredHackingLevel, server.GrowthParameter, server.HasBackdoor, server.RequiredPorts, server.IsCloudServer)));
        Assert.Equal(snapshot.Connections.ToArray(), restored.Connections.ToArray());
        Assert.Equal(snapshot.PlayerSkillExperience, restored.PlayerSkillExperience);
        Assert.Equal(snapshot.Files.ToArray(), restored.Files.ToArray());
        Assert.Equal(snapshot.Directories.ToArray(), restored.Directories.ToArray());
        Assert.Equal(snapshot.PlayerWorkingDirectory, restored.PlayerWorkingDirectory);
        Assert.Equal(snapshot.HomeServerId, restored.HomeServerId);
        Assert.Equal(snapshot.CurrentServerId, restored.CurrentServerId);
        Assert.Equal(snapshot.DiscoveredServerIds.ToArray(), restored.DiscoveredServerIds.ToArray());
        Assert.Equal(snapshot.BotnetTotalEarned, restored.BotnetTotalEarned);
        Assert.Equal(snapshot.BotnetNodes.ToArray(), restored.BotnetNodes.ToArray());
        Assert.Equal(snapshot.Activity, restored.Activity);
        Assert.Equal(snapshot.CompanyReputation, restored.CompanyReputation);
        Assert.Equal(snapshot.Employment, restored.Employment);
        Assert.Equal(snapshot.PurchasedProgramIds, restored.PurchasedProgramIds);
        Assert.Equal(snapshot.FactionInvited, restored.FactionInvited);
        Assert.Equal(snapshot.FactionJoined, restored.FactionJoined);
        Assert.Equal(snapshot.FactionReputation, restored.FactionReputation);
        Assert.Equal(snapshot.FactionFavor, restored.FactionFavor);
        Assert.Equal(snapshot.InstalledAugmentations, restored.InstalledAugmentations);
        Assert.Equal(snapshot.QueuedAugmentations, restored.QueuedAugmentations);
        Assert.Equal(snapshot.AugmentationInstallCount, restored.AugmentationInstallCount);
        Assert.Equal(snapshot.ProgressionMode, restored.ProgressionMode);
        Assert.Equal(snapshot.ProgressionRunId, restored.ProgressionRunId);
        Assert.Equal(snapshot.CompletedMilestoneIds, restored.CompletedMilestoneIds);
        Assert.Equal(snapshot.HasResolvedHackAttempt, restored.HasResolvedHackAttempt);
        Assert.Equal(snapshot.CompletedDialogueEntryIds, restored.CompletedDialogueEntryIds);
        Assert.Equal(
            snapshot.CommittedDialogueChoices.Select(choice => choice.EntryId).ToArray(),
            restored.CommittedDialogueChoices.Select(choice => choice.EntryId).ToArray());
        for (var index = 0; index < snapshot.CommittedDialogueChoices.Length; index++)
        {
            Assert.Equal(
                snapshot.CommittedDialogueChoices[index].ReplyIds.ToArray(),
                restored.CommittedDialogueChoices[index].ReplyIds.ToArray());
        }
        Assert.Equal(snapshot.PendingDialogueSceneIds, restored.PendingDialogueSceneIds);
        Assert.Equal(snapshot.PendingNarrativeDeliveries, restored.PendingNarrativeDeliveries);
        Assert.Equal(snapshot.AcknowledgedNarrativeDeliveryIds, restored.AcknowledgedNarrativeDeliveryIds);
        var restoredProcess = Assert.Single(restored.ScriptProcesses);
        Assert.Equal(remoteId, restoredProcess.HostServerId);
        Assert.Equal("tools/farm.cx", restoredProcess.Filename);
        Assert.Equal(["n00dles", "--fast"], restoredProcess.Args.ToArray());
        Assert.Equal(3, restoredProcess.Threads);
        Assert.Equal(Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"), restoredProcess.StorageId);
        AssertStorageValueEqual(new PersistedScriptValue.TextValue("n00dles"), restoredProcess.Storage["target"]);
        AssertStorageValueEqual(new PersistedScriptValue.Int32Value(3), restoredProcess.Storage["count"]);
        AssertStorageValueEqual(new PersistedScriptValue.Int64Value(5000000000L), restoredProcess.Storage["big"]);
        AssertStorageValueEqual(new PersistedScriptValue.RealValue(2.0), restoredProcess.Storage["whole"]);
        AssertStorageValueEqual(new PersistedScriptValue.RealValue(1.5), restoredProcess.Storage["ratio"]);
        AssertStorageValueEqual(new PersistedScriptValue.BoolValue(true), restoredProcess.Storage["flag"]);
        AssertStorageValueEqual(PersistedScriptValue.Null, restoredProcess.Storage["nothing"]);
        AssertStorageValueEqual(
            new PersistedScriptValue.ListValue(
                [new PersistedScriptValue.TextValue("a"), new PersistedScriptValue.Int32Value(2)]),
            restoredProcess.Storage["items"]);
        AssertStorageValueEqual(
            new PersistedScriptValue.MapValue(
                ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("deep", new PersistedScriptValue.RealValue(0.25))),
            restoredProcess.Storage["nested"]);
        Assert.Equal(snapshot.Servers[1].SupportedPorts, restored.Servers[1].SupportedPorts);
        Assert.Equal(snapshot.Servers[1].OpenedPorts, restored.Servers[1].OpenedPorts);
        Assert.Equal(snapshot.Servers[1].RequiredPorts, restored.Servers[1].RequiredPorts);
    }

    [Fact]
    public void Deserialize_V11TutorialSaveWithBackdoor_GrantsFirstBackdoorMilestone()
    {
        var homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var snapshot = CreateMinimalSnapshot() with
        {
            ProgressionMode = "Tutorial",
            ProgressionRunId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
            Servers = [new GameSaveServerSnapshot(homeId, "home", 0m, 100m, 1, 1, 8, true) { HasBackdoor = true }]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        document["formatVersion"] = 11;

        var restored = serializer.Deserialize(document.ToJsonString());

        Assert.Equal("Tutorial", restored.ProgressionMode);
        Assert.Contains("tutorial.expansion.first-backdoor", restored.CompletedMilestoneIds);
    }

    [Fact]
    public void Deserialize_PreM8SaveWithBackdoor_RemainsFreeplayWithoutTutorialMilestones()
    {
        var homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var snapshot = CreateMinimalSnapshot() with
        {
            Servers = [new GameSaveServerSnapshot(homeId, "home", 0m, 100m, 1, 1, 8, true) { HasBackdoor = true }]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        document["formatVersion"] = 8;
        var payload = document["payload"]!.AsObject();
        payload.Remove("progressionMode");
        payload.Remove("progressionRunId");
        payload.Remove("completedMilestoneIds");

        var restored = serializer.Deserialize(document.ToJsonString());

        Assert.Equal("Freeplay", restored.ProgressionMode);
        Assert.Null(restored.ProgressionRunId);
        Assert.Empty(restored.CompletedMilestoneIds);
    }

    [Fact]
    public void Deserialize_V11FreeplaySaveWithBackdoor_DoesNotCreateTutorialMilestones()
    {
        var homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var snapshot = CreateMinimalSnapshot() with
        {
            ProgressionMode = "Freeplay",
            ProgressionRunId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
            CompletedMilestoneIds = [],
            Servers = [new GameSaveServerSnapshot(homeId, "home", 0m, 100m, 1, 1, 8, true) { HasBackdoor = true }]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        document["formatVersion"] = 11;

        var restored = serializer.Deserialize(document.ToJsonString());

        Assert.Equal("Freeplay", restored.ProgressionMode);
        Assert.Empty(restored.CompletedMilestoneIds);
    }

    [Fact]
    public void Deserialize_V10Save_AddsEmptyDialogueAndNarrativeDeliveryState()
    {
        var document = JsonNode.Parse(serializer.Serialize(CreateMinimalSnapshot()))!.AsObject();
        document["formatVersion"] = 10;
        var payload = document["payload"]!.AsObject();
        payload.Remove("completedDialogueEntryIds");
        payload.Remove("committedDialogueChoices");
        payload.Remove("pendingDialogueSceneIds");
        payload.Remove("pendingNarrativeDeliveries");
        payload.Remove("acknowledgedNarrativeDeliveryIds");

        var restored = serializer.Deserialize(document.ToJsonString());

        Assert.Empty(restored.CompletedDialogueEntryIds);
        Assert.Empty(restored.CommittedDialogueChoices);
        Assert.Empty(restored.PendingDialogueSceneIds);
        Assert.Empty(restored.PendingNarrativeDeliveries);
        Assert.Empty(restored.AcknowledgedNarrativeDeliveryIds);
    }

    [Fact]
    public void Deserialize_V10SaveWithDeliveryState_PreservesExistingCollections()
    {
        var snapshot = CreateMinimalSnapshot() with
        {
            CompletedDialogueEntryIds = ["topic.remembered"],
            CommittedDialogueChoices = [new GameSaveDialogueChoiceSetSnapshot("topic.remembered", ["reply.done"])],
            PendingDialogueSceneIds = ["scene.waiting"],
            PendingNarrativeDeliveries =
            [
                new NarrativeDelivery("permanent:event.pending", "event.pending", "act-1", "system", "Pending", NarrativeDeliveryScope.Permanent, 1)
            ],
            AcknowledgedNarrativeDeliveryIds = ["permanent:event.acknowledged"]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        document["formatVersion"] = 10;

        var restored = serializer.Deserialize(document.ToJsonString());

        Assert.Equal(snapshot.CompletedDialogueEntryIds, restored.CompletedDialogueEntryIds);
        Assert.Equal(
            snapshot.CommittedDialogueChoices.Select(choice => choice.EntryId).ToArray(),
            restored.CommittedDialogueChoices.Select(choice => choice.EntryId).ToArray());
        for (var index = 0; index < snapshot.CommittedDialogueChoices.Length; index++)
        {
            Assert.Equal(
                snapshot.CommittedDialogueChoices[index].ReplyIds.ToArray(),
                restored.CommittedDialogueChoices[index].ReplyIds.ToArray());
        }
        Assert.Equal(snapshot.PendingDialogueSceneIds, restored.PendingDialogueSceneIds);
        Assert.Equal(snapshot.PendingNarrativeDeliveries, restored.PendingNarrativeDeliveries);
        Assert.Equal(snapshot.AcknowledgedNarrativeDeliveryIds, restored.AcknowledgedNarrativeDeliveryIds);
    }

    [Fact]
    public void Deserialize_WhenNarrativeDeliveryScopeIsUnknown_ThrowsSaveFormatException()
    {
        var document = JsonNode.Parse(serializer.Serialize(CreateMinimalSnapshot() with
        {
            PendingNarrativeDeliveries =
            [
                new NarrativeDelivery("permanent:event.pending", "event.pending", "act-1", "system", "Pending", NarrativeDeliveryScope.Permanent, 1)
            ]
        }))!.AsObject();
        document["payload"]!["pendingNarrativeDeliveries"]![0]!["scope"] = "Unknown";

        Assert.Throws<SaveFormatException>(() => serializer.Deserialize(document.ToJsonString()));
    }

    [Fact]
    public void Deserialize_SaveWithoutFirstHackState_TreatsGuaranteeAsConsumed()
    {
        var document = JsonNode.Parse(serializer.Serialize(CreateMinimalSnapshot() with
        {
            HasResolvedHackAttempt = false
        }))!.AsObject();
        document["payload"]!.AsObject().Remove("hasResolvedHackAttempt");

        var restored = serializer.Deserialize(document.ToJsonString());

        Assert.True(restored.HasResolvedHackAttempt);
    }

    [Fact]
    public void SerializeAndDeserialize_PreservesRandomState()
    {
        var snapshot = CreateMinimalSnapshot() with { RandomState = ulong.MaxValue - 5 };

        var restored = serializer.Deserialize(serializer.Serialize(snapshot));

        Assert.Equal(ulong.MaxValue - 5, restored.RandomState);
    }

    [Fact]
    public void SerializeAndDeserialize_WithoutRandomState_RestoresNone()
    {
        var restored = serializer.Deserialize(serializer.Serialize(CreateMinimalSnapshot()));

        Assert.Null(restored.RandomState);
    }

    [Fact]
    public void SerializeAndDeserialize_ProcessWithoutArguments_RestoresEmptyArguments()
    {
        var hostId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var snapshot = CreateMinimalSnapshot() with
        {
            ScriptProcesses = [new(hostId, "loop.cx", [], 1)]
        };

        var restored = serializer.Deserialize(serializer.Serialize(snapshot));

        var process = Assert.Single(restored.ScriptProcesses);
        Assert.Equal("loop.cx", process.Filename);
        Assert.Empty(process.Args);
        Assert.Equal(1, process.Threads);
    }

    [Fact]
    public void Deserialize_SaveWithoutScriptProcesses_RestoresNone()
    {
        var snapshot = CreateMinimalSnapshot() with
        {
            ScriptProcesses = [new(Guid.NewGuid(), "loop.cx", [], 1)]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        document["payload"]!.AsObject().Remove("scriptProcesses");

        var restored = serializer.Deserialize(document.ToJsonString());

        Assert.Empty(restored.ScriptProcesses);
    }

    [Fact]
    public void Deserialize_SaveWithoutScriptStorageFields_RestoresEmptyStorage()
    {
        var storageId = Guid.NewGuid();
        var snapshot = CreateMinimalSnapshot() with
        {
            ScriptProcesses = [new(Guid.NewGuid(), "loop.cx", [], 1)
            {
                StorageId = storageId,
                Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("target", new PersistedScriptValue.TextValue("n00dles"))
            }]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        var process = document["payload"]!.AsObject()["scriptProcesses"]!.AsArray()[0]!.AsObject();
        process.Remove("storageId");
        process.Remove("storage");

        var restored = serializer.Deserialize(document.ToJsonString());

        var restoredProcess = Assert.Single(restored.ScriptProcesses);
        Assert.Equal(Guid.Empty, restoredProcess.StorageId);
        Assert.Empty(restoredProcess.Storage);
    }

    [Fact]
    public void Deserialize_WhenScriptStorageIdIsInvalid_ThrowsSaveFormatException()
    {
        var snapshot = CreateMinimalSnapshot() with
        {
            ScriptProcesses = [new(Guid.NewGuid(), "loop.cx", [], 1) { StorageId = Guid.NewGuid() }]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        document["payload"]!.AsObject()["scriptProcesses"]!.AsArray()[0]!.AsObject()["storageId"] = "not-a-guid";

        Assert.Throws<SaveFormatException>(() => serializer.Deserialize(document.ToJsonString()));
    }

    [Fact]
    public void Deserialize_SaveWithRawScriptStorageValues_RestoresThemByFit()
    {
        // Saves written by the interim raw-number representation (before tagged values) still load:
        // bare JSON numbers become int32/int64/real by fit instead of failing the load.
        var snapshot = CreateMinimalSnapshot() with
        {
            ScriptProcesses = [new(Guid.NewGuid(), "loop.cx", [], 1)
            {
                Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("count", new PersistedScriptValue.Int32Value(3))
                    .Add("big", new PersistedScriptValue.Int64Value(5000000000L))
                    .Add("ratio", new PersistedScriptValue.RealValue(1.5))
                    .Add("target", new PersistedScriptValue.TextValue("n00dles"))
            }]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        var process = document["payload"]!.AsObject()["scriptProcesses"]!.AsArray()[0]!.AsObject();
        process.Remove("storageEncoding");
        var storage = process["storage"]!.AsObject();
        storage["count"] = JsonValue.Create(3);
        storage["big"] = JsonValue.Create(5000000000L);
        storage["ratio"] = JsonValue.Create(1.5);
        storage["target"] = JsonValue.Create("n00dles");

        var restored = serializer.Deserialize(document.ToJsonString());

        var restoredStorage = Assert.Single(restored.ScriptProcesses).Storage;
        AssertStorageValueEqual(new PersistedScriptValue.Int32Value(3), restoredStorage["count"]);
        AssertStorageValueEqual(new PersistedScriptValue.Int64Value(5000000000L), restoredStorage["big"]);
        AssertStorageValueEqual(new PersistedScriptValue.RealValue(1.5), restoredStorage["ratio"]);
        AssertStorageValueEqual(new PersistedScriptValue.TextValue("n00dles"), restoredStorage["target"]);
    }

    [Fact]
    public void Deserialize_WhenScriptStorageKindIsUnknown_ThrowsSaveFormatException()
    {
        var snapshot = CreateMinimalSnapshot() with
        {
            ScriptProcesses = [new(Guid.NewGuid(), "loop.cx", [], 1)
            {
                Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("target", new PersistedScriptValue.TextValue("n00dles"))
            }]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        var tagged = document["payload"]!.AsObject()["scriptProcesses"]!.AsArray()[0]!.AsObject()["storage"]!.AsObject()["target"]!.AsObject();
        tagged["kind"] = "bogus";
        tagged["textValue"] = "n00dles";

        Assert.Throws<SaveFormatException>(() => serializer.Deserialize(document.ToJsonString()));
    }


    [Fact]
    public void Deserialize_WhenTaggedScriptStorageValueIsMissingItsPayload_ThrowsSaveFormatException()
    {
        var snapshot = CreateMinimalSnapshot() with
        {
            ScriptProcesses = [new(Guid.NewGuid(), "loop.cx", [], 1)
            {
                Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("count", new PersistedScriptValue.Int32Value(7))
            }]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        var count = document["payload"]!.AsObject()["scriptProcesses"]!.AsArray()[0]!
            .AsObject()["storage"]!.AsObject()["count"]!.AsObject();
        count.Remove("int32Value");

        Assert.Throws<SaveFormatException>(() => serializer.Deserialize(document.ToJsonString()));
    }

    [Fact]
    public void Deserialize_LegacyRawStorageMapWithTagLikeKeys_RestoresItAsMap()
    {
        var snapshot = CreateMinimalSnapshot() with
        {
            ScriptProcesses = [new(Guid.NewGuid(), "loop.cx", [], 1)
            {
                Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("data", new PersistedScriptValue.MapValue(
                        ImmutableDictionary<string, PersistedScriptValue>.Empty
                            .Add("$storageValue", new PersistedScriptValue.BoolValue(true))
                            .Add("kind", new PersistedScriptValue.TextValue("map"))
                            .Add("value", new PersistedScriptValue.Int32Value(12))))
            }]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        var process = document["payload"]!.AsObject()["scriptProcesses"]!.AsArray()[0]!.AsObject();
        process.Remove("storageEncoding");
        var data = process["storage"]!.AsObject()["data"]!.AsObject();
        data.Remove("$storageValue");
        data.Remove("kind");
        data.Remove("entries");
        data["$storageValue"] = JsonValue.Create(true);
        data["kind"] = JsonValue.Create("map");
        data["value"] = JsonValue.Create(12);

        var restored = serializer.Deserialize(document.ToJsonString());
        var map = Assert.IsType<PersistedScriptValue.MapValue>(Assert.Single(restored.ScriptProcesses).Storage["data"]);

        Assert.Equal(new PersistedScriptValue.BoolValue(true), map.Entries["$storageValue"]);
        Assert.Equal(new PersistedScriptValue.TextValue("map"), map.Entries["kind"]);
        Assert.Equal(new PersistedScriptValue.Int32Value(12), map.Entries["value"]);
    }

    private static void AssertStorageValueEqual(PersistedScriptValue expected, PersistedScriptValue actual)
    {
        Assert.Equal(expected.GetType(), actual.GetType());
        switch ((expected, actual))
        {
            case (PersistedScriptValue.ListValue expectedList, PersistedScriptValue.ListValue actualList):
                Assert.Equal(expectedList.Items.Length, actualList.Items.Length);
                for (var index = 0; index < expectedList.Items.Length; index++)
                    AssertStorageValueEqual(expectedList.Items[index], actualList.Items[index]);
                break;
            case (PersistedScriptValue.MapValue expectedMap, PersistedScriptValue.MapValue actualMap):
                Assert.Equal(expectedMap.Entries.Count, actualMap.Entries.Count);
                foreach (var (key, expectedValue) in expectedMap.Entries)
                    AssertStorageValueEqual(expectedValue, actualMap.Entries[key]);
                break;
            default:
                Assert.Equal(expected, actual);
                break;
        }
    }

    [Fact]
    public void Deserialize_WhenScriptProcessHostIdIsInvalid_ThrowsSaveFormatException()
    {
        var snapshot = CreateMinimalSnapshot() with
        {
            ScriptProcesses = [new(Guid.NewGuid(), "loop.cx", [], 1)]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        document["payload"]!.AsObject()["scriptProcesses"]!.AsArray()[0]!.AsObject()["hostServerId"] = "not-a-guid";

        Assert.Throws<SaveFormatException>(() => serializer.Deserialize(document.ToJsonString()));
    }

    [Fact]
    public void Deserialize_V7Save_AddsEmptyProgramAndPortCollections()
    {
        var document = JsonNode.Parse(serializer.Serialize(CreateMinimalSnapshot()))!.AsObject();
        document["formatVersion"] = 7;
        var payload = document["payload"]!.AsObject();
        payload.Remove("purchasedProgramIds");
        payload.Remove("factionInvited");
        payload.Remove("factionJoined");
        payload.Remove("factionReputation");
        payload.Remove("factionFavor");
        payload.Remove("installedAugmentations");
        payload.Remove("queuedAugmentations");
        payload.Remove("augmentationInstallCount");
        var restored = serializer.Deserialize(document.ToJsonString());
        Assert.Empty(restored.PurchasedProgramIds);
        Assert.Empty(restored.Servers);
    }

    [Fact]
    public void Deserialize_V6Save_AddsEmptyEmploymentCollections()
    {
        var document = JsonNode.Parse(serializer.Serialize(CreateMinimalSnapshot()))!.AsObject();
        document["formatVersion"] = 6;
        var payload = document["payload"]!.AsObject();
        payload.Remove("activity");
        payload.Remove("companyReputation");
        payload.Remove("employment");

        var restored = serializer.Deserialize(document.ToJsonString());

        Assert.Null(restored.Activity);
        Assert.Empty(restored.CompanyReputation);
        Assert.Empty(restored.Employment);
    }

    private static GameSaveSnapshot CreateMinimalSnapshot() =>
        new(
            DateTimeOffset.Parse("2026-12-01T10:15:00+01:00"),
            0m,
            TimeSpan.Zero,
            TimeSpan.Zero,
            0,
            1,
            [],
            [],
            "nullbyte.default",
            "1.0.0")
        {
            ProgressionRunId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd")
        };

    [Fact]
    public void Serialize_SnapshotWithDuplicatePendingDeliverySequences_ThrowsSaveFormatException()
    {
        var snapshot = CreateMinimalSnapshot() with
        {
            PendingNarrativeDeliveries =
            [
                new NarrativeDelivery("permanent:event.first", "event.first", "act-1", "system", "First", NarrativeDeliveryScope.Permanent, 1),
                new NarrativeDelivery("permanent:event.second", "event.second", "act-1", "system", "Second", NarrativeDeliveryScope.Permanent, 1)
            ]
        };

        Assert.Throws<SaveFormatException>(() => serializer.Serialize(snapshot));
    }

    [Fact]
    public void Serialize_SnapshotWithoutProgressionRunId_ThrowsSaveFormatException()
    {
        var snapshot = CreateMinimalSnapshot() with { ProgressionRunId = null };

        Assert.Throws<SaveFormatException>(() => serializer.Serialize(snapshot));
    }

    [Fact]
    public void Deserialize_CurrentFormatWithoutProgressionFields_ThrowsSaveFormatException()
    {
        var document = JsonNode.Parse(serializer.Serialize(CreateMinimalSnapshot()))!.AsObject();
        var payload = document["payload"]!.AsObject();
        payload.Remove("progressionMode");
        payload.Remove("completedMilestoneIds");

        Assert.Throws<SaveFormatException>(() => serializer.Deserialize(document.ToJsonString()));
    }

    [Fact]
    public void Deserialize_V9Save_MigratesToFreeplayWithEmptyTutorialHistory()
    {
        var document = JsonNode.Parse(serializer.Serialize(CreateMinimalSnapshot()))!.AsObject();
        document["formatVersion"] = 9;
        var payload = document["payload"]!.AsObject();
        payload.Remove("progressionMode");
        payload.Remove("progressionRunId");
        payload.Remove("completedMilestoneIds");

        var restored = serializer.Deserialize(document.ToJsonString());

        Assert.Equal("Freeplay", restored.ProgressionMode);
        Assert.Null(restored.ProgressionRunId);
        Assert.Empty(restored.CompletedMilestoneIds);
    }

    [Fact]
    public void Deserialize_V8Save_AddsNonCloudServerMarker()
    {
        var homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var snapshot = CreateMinimalSnapshot() with
        {
            Servers = [new(homeId, "home", 0m, 0m, 1, 1, 8, true) { IsCloudServer = true }]
        };
        var document = JsonNode.Parse(serializer.Serialize(snapshot))!.AsObject();
        document["formatVersion"] = 8;
        document["payload"]!.AsObject()["servers"]!.AsArray()[0]!.AsObject().Remove("isCloudServer");

        var restored = serializer.Deserialize(document.ToJsonString());

        Assert.False(restored.Servers[0].IsCloudServer);
    }

    [Fact]
    public void Deserialize_V1Fixture_MigratesClockAndContentFields()
    {
        const string json = """
            {
              "formatVersion": 1,
              "payload": {
                "createdAt": "2026-12-01T10:15:00+00:00",
                "playerMoney": 250.75,
                "elapsedGameTimeTicks": 450000000,
                "speedMultiplier": 3,
                "servers": [
                  {
                    "id": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                    "hostname": "home",
                    "money": 0,
                    "maximumMoney": 0,
                    "minimumSecurity": 1,
                    "security": 1,
                    "ramGb": 8,
                    "hasRootAccess": true
                  }
                ],
                "connections": []
              }
            }
            """;

        var snapshot = serializer.Deserialize(json);
        Assert.Equal(250.75m, snapshot.PlayerMoney);
        Assert.Equal(TimeSpan.FromSeconds(45), snapshot.SimulationTime);
        Assert.Equal(TimeSpan.Zero, snapshot.AccumulatedTime);
        Assert.Equal(0, snapshot.SimulationTick);
        Assert.Equal(3, snapshot.SpeedMultiplier);
        Assert.Equal("legacy.unknown", snapshot.ContentId);
        Assert.Equal("unknown", snapshot.ContentVersion);
        Assert.Equal("Freeplay", snapshot.ProgressionMode);
        Assert.Empty(snapshot.CompletedMilestoneIds);
        Assert.Empty(snapshot.PlayerSkillExperience);
        Assert.Empty(snapshot.Files);
        Assert.Empty(snapshot.Directories);
        Assert.Equal("", snapshot.PlayerWorkingDirectory);
        Assert.Empty(snapshot.BotnetNodes);
        Assert.Equal(0, snapshot.BotnetTotalEarned);
        Assert.Single(snapshot.Servers);
        Assert.Equal("home", snapshot.Servers[0].Hostname);
        Assert.Equal(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), snapshot.Servers[0].Id);
    }

    [Fact]
    public void Deserialize_V4Fixture_AddsEmptyVirtualFileSystemAndRootDirectory()
    {
        const string json = """
            {
              "formatVersion": 4,
              "payload": {
                "createdAt": "2026-12-01T10:15:00+00:00",
                "playerMoney": 10,
                "simulationTimeTicks": 0,
                "accumulatedTimeTicks": 0,
                "simulationTick": 0,
                "speedMultiplier": 1,
                "contentId": "nullbyte.default",
                "contentVersion": "1.0.0",
                "servers": [],
                "connections": [],
                "playerSkillExperience": {}
              }
            }
            """;

        var snapshot = serializer.Deserialize(json);

        Assert.Empty(snapshot.Files);
        Assert.Empty(snapshot.Directories);
        Assert.Equal("", snapshot.PlayerWorkingDirectory);
    }

    [Fact]
    public void Deserialize_V5Fixture_AddsAnEmptyBotnet()
    {
        const string json = """
            {
              "formatVersion": 5,
              "payload": {
                "createdAt": "2026-12-01T10:15:00+00:00",
                "playerMoney": 10,
                "simulationTimeTicks": 0,
                "accumulatedTimeTicks": 0,
                "simulationTick": 0,
                "speedMultiplier": 1,
                "contentId": "nullbyte.default",
                "contentVersion": "1.0.0",
                "servers": [],
                "connections": [],
                "playerSkillExperience": {},
                "files": [],
                "directories": [],
                "playerWorkingDirectory": "",
                "discoveredServerIds": []
              }
            }
            """;

        var snapshot = serializer.Deserialize(json);

        Assert.Equal(0, snapshot.BotnetTotalEarned);
        Assert.Empty(snapshot.BotnetNodes);
    }

    [Fact]
    public void Deserialize_WhenJsonIsMalformed_ThrowsSaveFormatException()
        => Assert.Throws<SaveFormatException>(() => serializer.Deserialize("{ not-json"));

    [Fact]
    public void Deserialize_WhenFormatVersionIsMissing_ThrowsSaveFormatException()
    {
        const string json = """{ "payload": {} }""";
        var exception = Assert.Throws<SaveFormatException>(() => serializer.Deserialize(json));
        Assert.Contains("formatVersion", exception.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void Deserialize_WhenFormatVersionIsUnsupported_ThrowsSaveFormatException(int version)
    {
        var json = $$"""
            {
              "formatVersion": {{version}},
              "payload": {}
            }
            """;
        var exception = Assert.Throws<SaveFormatException>(() => serializer.Deserialize(json));
        Assert.Contains("version", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Deserialize_WhenRequiredPayloadMemberIsMissing_ThrowsSaveFormatException()
    {
        const string json = """
            {
              "formatVersion": 2,
              "payload": {
                "createdAt": "2026-12-01T10:15:00+00:00",
                "playerMoney": 10,
                "elapsedGameTimeTicks": 0,
                "contentId": "nullbyte.default",
                "contentVersion": "1.0.0",
                "speedMultiplier": 1,
                "servers": []
              }
            }
            """;
        Assert.Throws<SaveFormatException>(() => serializer.Deserialize(json));
    }

    [Fact]
    public void Deserialize_WhenServerIdIsInvalid_ThrowsSaveFormatException()
    {
        const string json = """
            {
              "formatVersion": 1,
              "payload": {
                "createdAt": "2026-12-01T10:15:00+00:00",
                "playerMoney": 10,
                "elapsedGameTimeTicks": 0,
                "speedMultiplier": 1,
                "servers": [
                  {
                    "id": "not-a-guid",
                    "hostname": "home",
                    "money": 0,
                    "maximumMoney": 0,
                    "minimumSecurity": 1,
                    "security": 1,
                    "ramGb": 8,
                    "hasRootAccess": true
                  }
                ],
                "connections": []
              }
            }
            """;
        Assert.Throws<SaveFormatException>(() => serializer.Deserialize(json));
    }
}

using NullByte.Core.Content;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Programs;
using NullByte.Presentation.Content;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;
using System.Text.Json.Nodes;

namespace NullByte.Presentation.Tests.Content;

public sealed class ContentLoaderTests
{
    [Fact]
    public void Load_CheckedInContent_ParsesCatalogBalanceAndNetwork()
    {
        var setup = new ContentLoader().LoadDefault();

        Assert.Equal(4, setup.Content.NarrativeEntries.Length);
        Assert.Single(setup.Content.Discoveries);
        Assert.Single(setup.Content.Dialogues);
        Assert.Equal(3, setup.Content.Unlocks.Length);
        Assert.Equal(3, setup.Content.JournalGuideEntries.Length);
        var bootstrapDiscovery = Assert.Single(setup.Content.Discoveries);
        Assert.Equal(GameContent.BootstrapDiscoveryId, bootstrapDiscovery.Id);
        Assert.Contains("{Hostname}", bootstrapDiscovery.TextTemplate, StringComparison.Ordinal);
        var bootstrapDialogue = Assert.Single(setup.Content.Dialogues);
        Assert.Equal(GameContent.BootstrapDialogueId, bootstrapDialogue.Id);
        Assert.Equal("start", bootstrapDialogue.RootNodeId);
        Assert.Equal(3, bootstrapDialogue.Nodes.Length);
        Assert.Equal(["query", "ignore"], bootstrapDialogue.Nodes[0].Replies.Select(reply => reply.Id));
        Assert.Empty(bootstrapDialogue.Nodes[1].Replies);
        Assert.Contains(setup.Content.Unlocks, unlock => unlock.Id == UnlockIds.DialogueCommand);
        Assert.Contains(
            setup.Content.JournalGuideEntries,
            entry => entry.Id == "guide.dialogue" && entry.RequiredUnlockIds.Contains(UnlockIds.DialogueCommand));
        Assert.Equal(2, setup.Content.Facilities.Length);
        Assert.Equal(3, setup.Content.Courses.Length);
        Assert.Single(setup.Content.Companies);
        Assert.Single(setup.Content.Crimes);

        Assert.Equal(6, setup.Content.Factions.Length);
        Assert.Equal(6, setup.Content.Factions.Length);
        Assert.Equal(16, setup.Content.Augmentations.Length);
        Assert.Single(setup.Content.Hardware);

        Assert.Equal(
            "First successful breach on {TargetHostname}. Something is listening back.",
            setup.Content.FindNarrativeEntry(GameContent.FirstHackEntryId)!.TextTemplate);
        var algorithms = setup.Content.FindCourse("algorithms")!;
        Assert.Equal(40m, algorithms.CostPerSecond);
        Assert.Empty(algorithms.AllowedFacilityIds);
        Assert.Equal(1d, setup.Content.FindFacility("rothman-university")!.ExperienceMultiplier);

        var ghostline = setup.Content.FindFaction(GameContent.GhostlineFactionId)!;
        Assert.Equal(3, ghostline.Requirements.Skills["hacking"]);
        Assert.Equal(5_000m, ghostline.Requirements.Money);
        Assert.Equal([FactionWorkKind.Hacking], ghostline.WorkKinds);
        var management = setup.Content.FindCourse("management")!;
        Assert.Equal(1.5d, management.ExperiencePerSecond["charisma"]);
        var omnitech = setup.Content.FindCompany(GameContent.OmnitechCompanyId)!;
        Assert.Equal(3, omnitech.Ranks.Length);
        Assert.Equal(2, omnitech.Ranks[1].Requirements.Skills["charisma"]);
        Assert.Equal(20d, omnitech.Ranks[2].Requirements.CompanyReputation);
        var mug = setup.Content.FindCrime(GameContent.MugCrimeId)!;
        Assert.Equal(TimeSpan.FromSeconds(1), mug.Duration);
        Assert.Equal(0.6d, mug.SuccessChance);
        Assert.Equal(6d, mug.SuccessExperience["hacking"]);
        Assert.Equal(3d, mug.SuccessExperience["charisma"]);
        Assert.Equal(1.5d, mug.FailureExperience["hacking"]);

        var cacheOptimizer = setup.Content.FindAugmentation("cache-optimizer")!;
        Assert.Equal(120_000m, cacheOptimizer.BasePrice);
        Assert.Equal(1.10d, cacheOptimizer.Effects[AugmentationModifier.HackingMoney]);
        Assert.Equal(["neural-overclock"], cacheOptimizer.Prerequisites);
        Assert.True(setup.Content.FindAugmentation(GameContent.NeurofluxGovernorAugmentationId)!.Repeatable);

        var hardware = Assert.Single(setup.Content.Hardware);
        Assert.Equal(GameContent.KestrelIxHardwareId, hardware.Id);
        Assert.Equal(HardwareOwnershipScope.Permanent, hardware.OwnershipScope);
        var effect = Assert.IsType<UnlockPresentationEffect>(Assert.Single(hardware.Effects));
        Assert.Equal(PresentationUnlockIds.EnhancedInterface, effect.FeatureId);

        var program = Assert.Single(setup.Content.Programs);
        Assert.Equal(GameContent.BruteSshProgramId, program.Id);
        Assert.Equal("BruteSSH", program.Name);
        Assert.Equal(1_000m, program.Price);
        Assert.False(string.IsNullOrWhiteSpace(program.Description));
        var programEffect = Assert.IsType<OpenServerPortEffect>(Assert.Single(program.Effects));
        Assert.Equal(ServerPort.Ssh, programEffect.Port);

        Assert.Equal(1.75d, setup.Balance.HackChanceSkillFactor);
        Assert.Equal(1.9d, setup.Balance.AugmentationQueuePriceGrowth);
        Assert.Equal(1.14d, setup.Balance.RepeatableAugmentationCostGrowth);
        Assert.Equal(0.8d, setup.Balance.UnfocusedRewardFactor);
        Assert.Equal(0.004d, setup.Balance.GrowSecurityIncrease);
        Assert.Equal(0.05d, setup.Balance.WeakenSecurityDecrease);
        Assert.Equal(3.2d, setup.Balance.GrowDurationMultiplier);
        Assert.Equal(4.0d, setup.Balance.WeakenDurationMultiplier);
        Assert.Equal(1.0d, setup.Balance.BackdoorDurationMultiplier);
        Assert.Equal(2.0d, setup.Balance.AnalyzeDurationSeconds);
        Assert.Equal(0.03d, setup.Balance.ServerBaseGrowthIncrement);
        Assert.Equal(1.0035d, setup.Balance.ServerMaximumGrowthRate);
        Assert.Equal(1.0d, setup.Balance.ServerGrowthMultiplier);
        Assert.Equal(5, setup.Balance.CloudServerMaxCount);
        Assert.Equal(100_000d, setup.Balance.CloudServerBaseCost);
        Assert.Equal(2d, setup.Balance.CloudServerCostGrowth);
        Assert.Equal(50_000d, setup.Balance.CloudServerRamUpgradeBaseCost);
        Assert.Equal(2d, setup.Balance.CloudServerRamUpgradeCostGrowth);

        Assert.Equal(new ServerId(Guid.Parse("11111111-1111-1111-1111-111111111111")), setup.HomeServerId);
        Assert.Contains(setup.Servers, server => server.Id == new ServerId(Guid.Parse("22222222-2222-2222-2222-222222222222")) && server.Hostname == "n00dles");
        Assert.Equal(5, setup.Servers.Length);
        Assert.Equal(4, setup.Connections.Length);
        Assert.Equal(5, setup.Files.Length);
        Assert.Equal(28d, setup.Servers.Single(server => server.Hostname == "n00dles").GrowthParameter);
        var home = setup.Servers.Single(server => server.Hostname == "home");
        Assert.True(home.StartingRootAccess);
        Assert.Empty(home.SupportedPorts);
        var n00dles = setup.Servers.Single(server => server.Hostname == "n00dles");
        Assert.True(n00dles.StartingRootAccess);
        var kiosk = setup.Servers.Single(server => server.Hostname == "kiosk-04");
        Assert.Equal([ServerPort.Ssh], kiosk.SupportedPorts);
        Assert.Equal(1, kiosk.RequiredPorts);
        Assert.False(kiosk.StartingRootAccess);
        Assert.Contains(setup.Files, file =>
            file.ServerId == new ServerId(Guid.Parse("11111111-1111-1111-1111-111111111111")) &&
            file.Path == "readme.txt" &&
            file.Content.Contains("NullByte starter node", StringComparison.Ordinal));
        Assert.Contains(setup.Files, file =>
            file.ServerId == new ServerId(Guid.Parse("22222222-2222-2222-2222-222222222222")) &&
            file.Path == GameContent.HardwareAdvertPath &&
            file.Content.Contains("Kestrel-IX", StringComparison.Ordinal));
    }

    [Fact]
    public void Load_MissingActivitiesFile_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.DeleteFile("activities.json");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("activities.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_UnknownSkillInCourse_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("activities.json", document =>
            document["courses"]!.AsArray()[0]!["experiencePerSecond"]!["luck"] = 1.0);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("unknown skill", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Load_CrimeWithNonPositiveDuration_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("activities.json", document =>
            document["crimes"]!.AsArray()[0]!["durationSeconds"] = 0.0);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("durationSeconds", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_CompanyRankWithDanglingCompanyRequirement_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("activities.json", document =>
            document["companies"]!.AsArray()[0]!["ranks"]!.AsArray()[2]!["requirements"]!["companyId"] = "missing");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("unknown company", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Load_MissingContentDirectory_ThrowsContentLoadException()
    {
        using var directory = new TemporaryDirectory();
        var missing = Path.Combine(directory.Path, "missing");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(missing));

        Assert.Contains("not found", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingManifest_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.DeleteFile("manifest.json");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("manifest.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_UnsupportedFormatVersion_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("manifest.json", manifest => manifest["formatVersion"] = 1);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("format version 1", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_FormatVersionTwo_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("manifest.json", manifest => manifest["formatVersion"] = 2);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("format version 2", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ServerMissingId_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("network.json", document =>
            document["servers"]!.AsArray()[0]!.AsObject().Remove("id"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("network.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MalformedServerId_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("network.json", document =>
            document["servers"]!.AsArray()[0]!["id"] = "home");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("network.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_LegacyHomeHostname_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("network.json", document =>
        {
            document.Remove("homeServerId");
            document["homeHostname"] = "home";
        });

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("network.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_FileWithLegacyHostname_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("network.json", document =>
        {
            var file = document["files"]!.AsArray()[0]!.AsObject();
            var id = file["serverId"]!.GetValue<string>();
            file.Remove("serverId");
            file["hostname"] = id;
        });

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("network.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingCloudBalanceProperty_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("balance.json", document => document.Remove("cloudServerBaseCost"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("balance.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_CloudBalanceGrowthBelowOne_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("balance.json", document => document["cloudServerCostGrowth"] = 0.5);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("CloudServerCostGrowth", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_InvalidCloudBalanceCost_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("balance.json", document => document["cloudServerRamUpgradeBaseCost"] = -1.0);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("CloudServerRamUpgradeBaseCost", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_HardwareGameplayUnlockKind_MapsGrantGameplayUnlockEffect()
    {
        using var content = new TemporaryContent();
        content.EditJson("hardware.json", document =>
            document["hardware"]!.AsArray()[0]!["effects"] = new JsonArray(
                new JsonObject { ["kind"] = "grantGameplayUnlock", ["unlockId"] = "unlocks.test" }));

        var setup = new ContentLoader().Load(content.Path);

        var hardware = Assert.Single(setup.Content.Hardware);
        var effect = Assert.IsType<GrantGameplayUnlockEffect>(Assert.Single(hardware.Effects));
        Assert.Equal("unlocks.test", effect.UnlockId);
    }

    [Fact]
    public void Load_HardwareRetiredProgressionUnlockKind_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("hardware.json", document =>
            document["hardware"]!.AsArray()[0]!["effects"] = new JsonArray(
                new JsonObject { ["kind"] = "grantProgressionUnlock", ["unlockId"] = "unlocks.test" }));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("Unknown hardware effect kind", exception.Message, StringComparison.Ordinal);
    }

    public static TheoryData<string> PathEscapeCases => new()
    {
        "../outside.json",
        "nested/../../outside.json",
        "C:/outside.json"
    };

    [Theory]
    [MemberData(nameof(PathEscapeCases))]
    public void Load_ManifestPathEscapesContentDirectory_ThrowsContentLoadException(string path)
    {
        using var content = new TemporaryContent();
        content.EditJson("manifest.json", manifest => manifest["narrative"] = path);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("path", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ManifestPathInsideSubdirectory_Loads()
    {
        using var content = new TemporaryContent();
        content.WriteFile("nested/narrative.json", File.ReadAllText(content.FilePath("narrative.json")));
        content.EditJson("manifest.json", manifest => manifest["narrative"] = "nested/narrative.json");

        var setup = new ContentLoader().Load(content.Path);

        Assert.Equal(4, setup.Content.NarrativeEntries.Length);
    }

    [Fact]
    public void Load_MissingReferencedFile_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.DeleteFile("narrative.json");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MalformedJson_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.WriteFile("narrative.json", "{ not json");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_UnknownProperty_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative.json", document =>
            document["entries"]!.AsArray()[0]!.AsObject()["unexpectedProperty"] = "value");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_DuplicateProperty_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.WriteFile(
            "narrative.json",
            """
            {
              "entries": [],
              "entries": []
            }
            """);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingRequiredProperty_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative.json", document =>
            document["entries"]!.AsArray()[0]!.AsObject().Remove("textTemplate"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingCollection_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative.json", document => document.Remove("entries"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("entries", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_NullEntry_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.WriteFile(
            "narrative.json",
            """{ "entries": [ null ], "discoveries": [], "dialogues": [], "unlocks": [], "journalGuideEntries": [] }""");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("null entries", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_DuplicateNarrativeEntryId_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative.json", document =>
        {
            var entries = document["entries"]!.AsArray();
            var duplicate = entries[0]!.DeepClone();
            entries.Add(duplicate);
        });

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("Duplicate narrative entry", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_DanglingFactionEnemy_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("factions.json", document =>
            document["factions"]!.AsArray()[1]!["enemies"] = new JsonArray("missing"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("unknown enemy", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_UnknownAugmentationModifier_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("augmentations.json", document =>
        {
            var effects = document["augmentations"]!.AsArray()[0]!["effects"]!.AsObject();
            var factor = effects["hackingSkill"]!.GetValue<double>();
            effects.Remove("hackingSkill");
            effects["unknownModifier"] = factor;
        });

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("Unknown augmentation effect modifier", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_UnknownHardwareEffectKind_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("hardware.json", document =>
            document["hardware"]!.AsArray()[0]!["effects"]!.AsArray()[0]!["kind"] = "unknown");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("Unknown hardware effect kind", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_HardwareEffectWithUnexpectedProperty_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("hardware.json", document =>
            document["hardware"]!.AsArray()[0]!["effects"]!.AsArray()[0]!["unlockId"] = "unlocks.extra");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("unexpected property", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_UnknownEnumString_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("hardware.json", document =>
            document["hardware"]!.AsArray()[0]!["ownershipScope"] = "invalid");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("hardware.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_NumericEnumValue_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("hardware.json", document =>
            document["hardware"]!.AsArray()[0]!["ownershipScope"] = 0);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("hardware.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingBalanceProperty_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("balance.json", document => document.Remove("hackBalanceFactor"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("balance.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_InvalidBalanceValue_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("balance.json", document => document["hackBalanceFactor"] = 0d);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("HackBalanceFactor", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingProgramsFile_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.DeleteFile("programs.json");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("programs.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_UnknownProgramEffectKind_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("programs.json", document =>
            document["programs"]!.AsArray()[0]!["effects"]!.AsArray()[0]!["kind"] = "unknown");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("Unknown program effect kind", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ProgramPortEffectWithoutPort_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("programs.json", document =>
            document["programs"]!.AsArray()[0]!["effects"]!.AsArray()[0]!.AsObject().Remove("port"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("requires 'port'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ProgramWithUnknownPort_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("programs.json", document =>
            document["programs"]!.AsArray()[0]!["effects"]!.AsArray()[0]!["port"] = "telnet");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("programs.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ServerRequiredPortsExceedSupportedPorts_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("network.json", document =>
            document["servers"]!.AsArray()[2]!["requiredPorts"] = 2);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("Required ports", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingNarrativeCompletionCollection_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative.json", document => document.Remove("dialogues"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("dialogues", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_DialogueWithUnknownNextNode_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative.json", document =>
            document["dialogues"]!.AsArray()[0]!["nodes"]!.AsArray()[0]!["replies"]!.AsArray()[0]!["nextNodeId"] = "missing");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("unknown node", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_GuideEntryWithUnknownUnlock_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative.json", document =>
            document["journalGuideEntries"]!.AsArray()[0]!["requiredUnlockIds"]!.AsArray()[0] = "unlocks.missing");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("unknown unlock", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_DuplicateUnlockId_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative.json", document =>
        {
            var unlocks = document["unlocks"]!.AsArray();
            unlocks.Add(unlocks[0]!.DeepClone());
        });

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("Duplicate unlock", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingDiscoveryTextTemplate_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative.json", document =>
            document["discoveries"]!.AsArray()[0]!.AsObject().Remove("textTemplate"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ServerMissingPortsFields_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("network.json", document =>
            document["servers"]!.AsArray()[0]!.AsObject().Remove("ports"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("network.json", exception.Message, StringComparison.Ordinal);
    }
}

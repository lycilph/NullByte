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

namespace NullByte.Presentation.Tests;

public sealed class ContentLoaderTests
{
    [Fact]
    public void Load_CheckedInBalanceWithComments_ParsesValues()
    {
        var balanceText = File.ReadAllText(Path.Combine(ContentLoader.DefaultDirectory, "balance.json"));

        Assert.Contains("// Hacking chance", balanceText, StringComparison.Ordinal);

        var setup = new ContentLoader().LoadDefault();

        Assert.Equal(240d, setup.Balance.HackBalanceFactor);
        Assert.Equal(2d, setup.Balance.AnalyzeDurationSeconds);
        Assert.Equal(1000m, setup.Balance.StartingMoney);
    }

    [Fact]
    public void Load_CheckedInContent_ParsesLegacyPackBalanceAndNetwork()
    {
        var setup = new ContentLoader().LoadDefault();

        Assert.Equal(4, setup.Content.Facilities.Length);
        Assert.Equal(8, setup.Content.Courses.Length);
        Assert.Equal(3, setup.Content.Companies.Length);
        Assert.Equal(6, setup.Content.Crimes.Length);
        Assert.Equal(8, setup.Content.Factions.Length);
        Assert.Equal(25, setup.Content.Augmentations.Length);
        Assert.Equal(7, setup.Content.Programs.Length);
        Assert.Single(setup.Content.Hardware);

        Assert.Equal(16, setup.Content.NarrativeEntries.Length);
        Assert.Equal(3, setup.Content.Discoveries.Length);
        Assert.Equal(10, setup.Content.Dialogues.Length);
        Assert.Equal(40, setup.Content.Unlocks.Length);
        Assert.Equal(14, setup.Content.JournalGuideEntries.Length);
        Assert.Equal(31, setup.Content.Rules.Length);
        Assert.Equal(15, setup.Content.MilestoneIds.Length);
        Assert.Contains(setup.Content.Unlocks, unlock => unlock.Id == UnlockIds.PlayerInspect && unlock.InitiallyAvailable);
        Assert.Single(setup.Content.Unlocks, unlock => unlock.InitiallyAvailable);
        Assert.Contains(setup.Content.Unlocks, unlock => unlock.Id == UnlockIds.ActionNuke);
        Assert.Contains(setup.Content.Unlocks, unlock => unlock.Id == UnlockIds.SystemDialog);
        Assert.Contains(setup.Content.Unlocks, unlock => unlock.Id == UnlockIds.HardwareCommand);
        Assert.DoesNotContain(setup.Content.Unlocks, unlock => unlock.Id == "unlocks.remote-connect");
        Assert.DoesNotContain(setup.Content.Unlocks, unlock => unlock.Id == "unlocks.dialogue-command");
        Assert.Contains(
            setup.Content.JournalGuideEntries,
            entry => entry.Id == "journal.system" && entry.RequiredUnlockIds.Contains(UnlockIds.SystemDialog));
        Assert.Contains(
            setup.Content.JournalGuideEntries,
            entry => entry.Id == "journal.hardware" && entry.RequiredUnlockIds.Contains(UnlockIds.HardwareCommand));
        Assert.DoesNotContain(setup.Content.JournalGuideEntries, entry => entry.Id == "journal.processes");
        Assert.DoesNotContain(setup.Content.JournalGuideEntries, entry => entry.Id == "journal.process-control");

        Assert.Contains(
            "Operation completed: {targetHostname}",
            setup.Content.FindNarrativeEntry("system.first-external-action")!.TextTemplate,
            StringComparison.Ordinal);
        Assert.Contains("Begin with: status", setup.Content.FindNarrativeEntry(GameContent.InitializationEntryId)!.TextTemplate);
        var baseline = setup.Content.FindDialogueEntry("scene.baseline")!;
        Assert.Equal(DialogueEntryKind.Scene, baseline.Kind);
        Assert.Equal("Expansion", baseline.Act);
        Assert.Equal("initialization", baseline.Category);
        Assert.Equal("I have a query regarding the new process.\n\nUse: system", baseline.PendingNotice);
        Assert.Equal(new MilestoneCompletedCondition(TestRuleIds.ExpansionFirstScript), baseline.Requirements);
        Assert.Contains(
            setup.Content.FindDialogueEntry("topic.what-am-i")!.Nodes[0].Additions,
            addition => addition.Id == "baseline-why" &&
                addition.Condition is DialogueChoiceRecordedCondition { EntryId: "scene.baseline", ReplyId: "why" });
        var discovery = setup.Content.FindDiscovery("archive.project-profile")!;
        Assert.Equal("n00dles", discovery.Hostname);
        Assert.Equal("etc/system/profile.cfg", discovery.Path);
        Assert.Equal("optional", discovery.Classification);

        Assert.Equal(FacilityKind.University, setup.Content.FindFacility("rothman-university")!.Kind);
        Assert.Equal(FacilityKind.Gym, setup.Content.FindFacility("iron-gym")!.Kind);
        Assert.Equal(FacilityKind.University, setup.Content.FindCourse("algorithms")!.Kind);
        Assert.Equal(FacilityKind.Gym, setup.Content.FindCourse("strength")!.Kind);
        var algorithms = setup.Content.FindCourse("algorithms")!;
        Assert.Equal(40m, algorithms.CostPerSecond);
        Assert.Empty(algorithms.AllowedFacilityIds);
        Assert.Equal(1d, setup.Content.FindFacility("rothman-university")!.ExperienceMultiplier);
        Assert.Equal(1d, setup.Content.FindCourse("management")!.ExperiencePerSecond["charisma"]);
        Assert.Equal(2d, setup.Content.FindCourse("leadership")!.ExperiencePerSecond["charisma"]);
        Assert.Equal(1d, setup.Content.FindCourse("strength")!.ExperiencePerSecond["strength"]);

        var ghostline = setup.Content.FindFaction(GameContent.GhostlineFactionId)!;
        Assert.Equal("ghostline", ghostline.Name);
        Assert.Equal(50, ghostline.Requirements.Skills["hacking"]);
        Assert.Equal(["phantom"], ghostline.Requirements.BackdooredServers);
        Assert.Equal([FactionWorkKind.Hacking, FactionWorkKind.Field], ghostline.WorkKinds);
        var redline = setup.Content.FindFaction(GameContent.RedlineFactionId)!;
        Assert.Equal(30, redline.Requirements.Skills["strength"]);
        Assert.Equal(100_000m, redline.Requirements.Money);
        Assert.Equal([FactionWorkKind.Field, FactionWorkKind.Security], redline.WorkKinds);
        var guild = setup.Content.FindFaction("ironclad-guild")!;
        Assert.Equal(4000d, guild.Requirements.CompanyReputationRequirements["ironclad-systems"]);

        var pixelworks = setup.Content.FindCompany("pixelworks")!;
        Assert.Equal(2, pixelworks.Careers.Length);
        Assert.Equal(5, pixelworks.Careers[0].Ranks.Length);
        Assert.Equal(5, pixelworks.Careers[1].Ranks.Length);
        Assert.Equal("software-intern", pixelworks.Careers[0].Ranks[0].Id);
        Assert.Equal("Software Intern", pixelworks.Careers[0].Ranks[0].Name);
        Assert.Equal(100d, pixelworks.Careers[0].Ranks[1].RequiredCompanyReputation);
        Assert.Equal(25, pixelworks.Careers[0].Ranks[1].RequiredSkills["hacking"]);
        Assert.Equal(25d, pixelworks.Careers[1].Ranks[0].ReputationSkillFloor);
        Assert.Equal(30, setup.Content.Companies.Sum(company => company.Careers.Sum(career => career.Ranks.Length)));

        var mug = setup.Content.FindCrime(GameContent.MugCrimeId)!;
        Assert.Equal("Mug", mug.Name);
        Assert.Equal(TimeSpan.FromSeconds(4), mug.Duration);
        Assert.Equal(720m, mug.MoneyReward);
        Assert.Equal(0.2d, mug.Difficulty);
        Assert.Equal(3d, mug.Experience["strength"]);
        Assert.Equal(1.5d, mug.SuccessWeights["strength"]);
        Assert.Equal(6, setup.Content.Crimes.Length);

        var cacheOptimizer = setup.Content.FindAugmentation("cache-optimizer")!;
        Assert.Equal("cache optimizer", cacheOptimizer.Name);
        Assert.Equal(120_000m, cacheOptimizer.BasePrice);
        Assert.Equal(1.10d, cacheOptimizer.Effects[AugmentationModifier.HackingMoney]);
        Assert.Equal(["neural-overclock"], cacheOptimizer.Prerequisites);
        Assert.True(setup.Content.FindAugmentation(GameContent.NeurofluxGovernorAugmentationId)!.Repeatable);
        Assert.Equal(1.10d, setup.Content.FindAugmentation("ghost-protocol")!.Effects[AugmentationModifier.HackingGrow]);
        Assert.Equal(1.15d, setup.Content.FindAugmentation("blackice-core")!.Effects[AugmentationModifier.HackingGrow]);
        var governor = setup.Content.FindAugmentation(GameContent.NeurofluxGovernorAugmentationId)!;
        Assert.Equal(1.01d, governor.Effects[AugmentationModifier.StrengthSkill]);
        Assert.Equal(1.01d, governor.Effects[AugmentationModifier.DefenseSkill]);
        Assert.Equal(1.01d, governor.Effects[AugmentationModifier.DexteritySkill]);
        Assert.Equal(1.01d, governor.Effects[AugmentationModifier.AgilitySkill]);
        Assert.Equal(1.01d, governor.Effects[AugmentationModifier.CharismaSkill]);
        Assert.Equal(1.01d, governor.Effects[AugmentationModifier.HackingExperience]);

        var hardware = Assert.Single(setup.Content.Hardware);
        Assert.Equal(GameContent.KestrelIxHardwareId, hardware.Id);
        Assert.Equal(HardwareOwnershipScope.Permanent, hardware.OwnershipScope);
        var effect = Assert.IsType<UnlockPresentationEffect>(Assert.Single(hardware.Effects));
        Assert.Equal(PresentationUnlockIds.EnhancedInterface, effect.FeatureId);

        var programs = setup.Content.Programs;
        Assert.Contains(programs, program => program.Id == "network-map" && program.Price == 500m &&
            Assert.Single(program.Effects) is GrantUnlockEffect { UnlockId: UnlockIds.NetworkMapTool });
        var brutessh = programs.Single(program => program.Id == GameContent.BruteSshProgramId);
        Assert.Equal("BruteSSH", brutessh.Name);
        Assert.Equal(1_000m, brutessh.Price);
        var expectedListings = new Dictionary<string, (string Tagline, ProgramCategory Category)>
        {
            ["network-map"] = ("See the whole board.", ProgramCategory.Network),
            ["nuke"] = ("One key. Every door.", ProgramCategory.Root),
            ["brutessh"] = ("Force the front door.", ProgramCategory.PortOpener),
            ["ftpcrack"] = ("Break the file vault.", ProgramCategory.PortOpener),
            ["relaysmtp"] = ("Bounce the mail relay.", ProgramCategory.PortOpener),
            ["httpworm"] = ("Crawl every web port.", ProgramCategory.PortOpener),
            ["sqlinject"] = ("Poison the database.", ProgramCategory.PortOpener)
        };
        Assert.Equal(expectedListings.Count, programs.Length);
        foreach (var program in programs)
        {
            var expected = expectedListings[program.Id];
            Assert.Equal(expected.Tagline, program.Tagline);
            Assert.Equal(expected.Category, program.Category);
        }

        Assert.Collection(
            brutessh.Effects,
            item => Assert.Equal(UnlockIds.PortSsh, Assert.IsType<GrantUnlockEffect>(item).UnlockId),
            item => Assert.Equal(ServerPort.Ssh, Assert.IsType<OpenServerPortEffect>(item).Port));
        var nukeProgram = programs.Single(program => program.Id == "nuke");
        Assert.Equal(100m, nukeProgram.Price);
        Assert.Equal(UnlockIds.ActionNuke, Assert.IsType<GrantUnlockEffect>(Assert.Single(nukeProgram.Effects)).UnlockId);
        Assert.Equal(1_500_000m, programs.Single(program => program.Id == "sqlinject").Price);

        Assert.Equal(1.75d, setup.Balance.HackChanceSkillFactor);
        Assert.Equal(5d, setup.Balance.HackTimeMultiplier);
        Assert.Equal(1d, setup.Balance.HackingIntelligenceBonus);
        Assert.Equal(1d, setup.Balance.HackingSpeedMultiplier);
        Assert.Equal(1d, setup.Balance.StrengthSkillMultiplier);
        Assert.Equal(1d, setup.Balance.DefenseSkillMultiplier);
        Assert.Equal(1d, setup.Balance.DexteritySkillMultiplier);
        Assert.Equal(1d, setup.Balance.AgilitySkillMultiplier);
        Assert.Equal(1d, setup.Balance.CharismaSkillMultiplier);
        Assert.Equal(1d, setup.Balance.CrimeExperienceMultiplier);
        Assert.Equal(0.25d, setup.Balance.CrimeFailureExperienceFactor);
        Assert.Equal(975d, setup.Balance.CrimeSkillDivisor);
        Assert.Equal(1d, setup.Balance.CrimeMoneyMultiplier);
        Assert.Equal(1d, setup.Balance.JobSalaryMultiplier);
        Assert.Equal(1d, setup.Balance.JobExperienceMultiplier);
        Assert.Equal(1d, setup.Balance.JobReputationMultiplier);
        Assert.Equal(975d, setup.Balance.JobReputationSkillDivisor);
        Assert.Equal(0.9d, setup.Balance.FactionFieldWorkFactor);
        Assert.Equal(0.8d, setup.Balance.FactionSecurityWorkFactor);
        Assert.Equal(1.9d, setup.Balance.AugmentationQueuePriceGrowth);
        Assert.Equal(1.14d, setup.Balance.RepeatableAugmentationCostGrowth);
        Assert.Equal(0.8d, setup.Balance.UnfocusedRewardFactor);
        Assert.Equal(2.0d, setup.Balance.AnalyzeDurationSeconds);
        Assert.Equal(1_000m, setup.Balance.StartingMoney);
        Assert.Equal(1.0035d, setup.Balance.ServerMaximumGrowthRate);
        Assert.Equal(5, setup.Balance.CloudServerMaxCount);

        Assert.Equal(new ServerId(Guid.Parse("5840a14e-5081-3c77-e3aa-ce786aeef7f4")), setup.HomeServerId);
        Assert.Equal(50, setup.Servers.Length);
        Assert.Equal(68, setup.Connections.Length);
        Assert.Equal(7, setup.Files.Length);
        Assert.Equal(28d, setup.Servers.Single(server => server.Hostname == "n00dles").GrowthParameter);
        var home = setup.Servers.Single(server => server.Hostname == "home");
        Assert.True(home.StartingRootAccess);
        Assert.Empty(home.SupportedPorts);
        Assert.True(setup.Files.All(file => file.ServerId != setup.HomeServerId ||
            file.Path is "readme.txt" or "notes/boot.txt" or "scripts/hello.cs"));
        var n00dles = setup.Servers.Single(server => server.Hostname == "n00dles");
        Assert.False(n00dles.StartingRootAccess);
        Assert.Single(setup.Servers, server => server.StartingRootAccess);
        var kiosk = setup.Servers.Single(server => server.Hostname == "kiosk-04");
        Assert.Empty(kiosk.SupportedPorts);
        Assert.Equal(0, kiosk.RequiredPorts);
        Assert.False(kiosk.StartingRootAccess);
        var sigma = setup.Servers.Single(server => server.Hostname == "sigma-cosmetics");
        Assert.Equal([ServerPort.Smtp], sigma.SupportedPorts);
        Assert.Equal(1, sigma.RequiredPorts);
        Assert.Equal(10, sigma.RequiredHackingLevel);
        Assert.Contains(setup.Files, file =>
            file.ServerId == setup.HomeServerId &&
            file.Path == "readme.txt" &&
            file.Content.Contains("NullByte starter node", StringComparison.Ordinal));
        Assert.Contains(setup.Files, file =>
            file.ServerId == n00dles.Id &&
            file.Path == GameContent.HardwareAdvertPath &&
            file.Content.Contains("Kestrel-IX", StringComparison.Ordinal));
        Assert.Contains(setup.Files, file => file.Path == "etc/system/profile.cfg");
        Assert.Contains(setup.Files, file => file.Path == "var/archive/worker-pool.cfg");
        Assert.Contains(setup.Files, file => file.Path == "var/log/runtime/dispatch-archive.log");
    }

    [Fact]
    public void Load_MissingCoursesFile_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.DeleteFile("courses.json");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("courses.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LoadForValidation_CrossContentErrorsInSplitFiles_ResolveOwningSourceFiles()
    {
        using var content = new TemporaryContent();
        content.EditJson("network-connections.json", document =>
            document["connections"]!.AsArray()[0]!["to"] = "11111111-1111-1111-1111-111111111111");
        content.EditJson("courses.json", document =>
            document["courses"]!.AsArray()[0]!["allowedFacilityIds"] = new JsonArray("missing-facility"));
        content.EditJson("network.json", document =>
            document["homeServerId"] = "22222222-2222-2222-2222-222222222222");

        var result = new ContentLoader().LoadForValidation(content.Path);

        Assert.True(result.HasErrors);
        Assert.Contains(result.Issues, issue =>
            issue.Code == "content.reference.missing" &&
            issue.SourceFile == "network-connections.json" &&
            issue.Section == "network" &&
            issue.JsonPath == "/connections/0");
        Assert.Contains(result.Issues, issue =>
            issue.Code == "content.reference.missing" &&
            issue.SourceFile == "courses.json" &&
            issue.Section == "activities" &&
            issue.JsonPath == "/courses/0/allowedFacilityIds/0");
        Assert.Contains(result.Issues, issue =>
            issue.Code == "content.reference.missing" &&
            issue.SourceFile == "network.json" &&
            issue.Section == "network" &&
            issue.JsonPath == "/homeServerId");
    }

    [Fact]
    public void Load_UnknownSkillInCourse_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("courses.json", document =>
            document["courses"]!.AsArray()[0]!["experiencePerSecond"]!["luck"] = 1.0);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("unknown skill", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Load_CrimeWithNonPositiveDuration_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("crimes.json", document =>
            document["crimes"]!.AsArray()[0]!["durationSeconds"] = 0.0);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("durationSeconds", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_FactionWithDanglingCompanyRequirement_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("factions.json", document =>
            document["factions"]!.AsArray()[6]!["requirements"]!["companyReputation"]!["missing"] = 1);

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
    public void Load_FormatVersionThree_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("manifest.json", manifest => manifest["formatVersion"] = 3);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("format version 3", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ServerMissingId_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("servers.json", document =>
            document["servers"]!.AsArray()[0]!.AsObject().Remove("id"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("servers.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MalformedServerId_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("servers.json", document =>
            document["servers"]!.AsArray()[0]!["id"] = "home");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("servers.json", exception.Message, StringComparison.Ordinal);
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
        content.EditJson("network-files.json", document =>
        {
            var file = document["files"]!.AsArray()[0]!.AsObject();
            var id = file["serverId"]!.GetValue<string>();
            file.Remove("serverId");
            file["hostname"] = id;
        });

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("network-files.json", exception.Message, StringComparison.Ordinal);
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
                new JsonObject { ["kind"] = "grantGameplayUnlock", ["unlockId"] = "host.controls" }));

        var setup = new ContentLoader().Load(content.Path);

        var hardware = Assert.Single(setup.Content.Hardware);
        var effect = Assert.IsType<GrantGameplayUnlockEffect>(Assert.Single(hardware.Effects));
        Assert.Equal("host.controls", effect.UnlockId);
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

    public static TheoryData<string> PathEscapeCases() => new()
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
        content.EditJson("manifest.json", manifest => manifest["narrative"]!.AsObject()["unlocks"] = path);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("path", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ManifestPathInsideSubdirectory_Loads()
    {
        using var content = new TemporaryContent();
        content.WriteFile("nested/narrative-entries.json", File.ReadAllText(content.FilePath("narrative-entries.json")));
        content.EditJson(
            "manifest.json",
            manifest => manifest["narrative"]!.AsObject()["entries"] = "nested/narrative-entries.json");

        var setup = new ContentLoader().Load(content.Path);

        Assert.Equal(16, setup.Content.NarrativeEntries.Length);
    }

    [Fact]
    public void Load_MissingReferencedFile_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.DeleteFile("narrative-entries.json");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative-entries.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MalformedJson_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.WriteFile("narrative-entries.json", "{ not json");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative-entries.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_UnknownProperty_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative-entries.json", document =>
            document["entries"]!.AsArray()[0]!.AsObject()["unexpectedProperty"] = "value");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative-entries.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_DuplicateProperty_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.WriteFile(
            "narrative-entries.json",
            """
            {
              "entries": [],
              "entries": []
            }
            """);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative-entries.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingRequiredProperty_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative-entries.json", document =>
            document["entries"]!.AsArray()[0]!.AsObject().Remove("textTemplate"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative-entries.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingCollection_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative-entries.json", document => document.Remove("entries"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("entries", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_NullEntry_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.WriteFile(
            "narrative-entries.json",
            """{ "entries": [ null ] }""");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("null entries", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_DuplicateNarrativeEntryId_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative-entries.json", document =>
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
            document["programs"]!.AsArray()[1]!["effects"]!.AsArray()[1]!.AsObject().Remove("port"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("requires 'port'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ProgramWithUnknownPort_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("programs.json", document =>
            document["programs"]!.AsArray()[1]!["effects"]!.AsArray()[1]!["port"] = "telnet");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("programs.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ProgramMissingTagline_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("programs.json", document =>
            document["programs"]!.AsArray()[0]!.AsObject().Remove("tagline"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("tagline", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Load_ProgramBlankTagline_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("programs.json", document =>
            document["programs"]!.AsArray()[0]!["tagline"] = "   ");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("tagline", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Load_ProgramMissingCategory_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("programs.json", document =>
            document["programs"]!.AsArray()[0]!.AsObject().Remove("category"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("category", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Load_ProgramUnknownCategory_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("programs.json", document =>
            document["programs"]!.AsArray()[0]!["category"] = "mystery");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("ProgramCategory", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ServerRequiredPortsExceedSupportedPorts_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("servers.json", document =>
            document["servers"]!.AsArray()[2]!["requiredPorts"] = 2);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("Required ports", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingNarrativeCompletionCollection_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative-dialogues.json", document => document.Remove("dialogues"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("dialogues", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_DialogueWithUnknownNextNode_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative-dialogues.json", document =>
        {
            var baseline = document["dialogues"]!.AsArray()
                .Single(entry => entry!["id"]!.GetValue<string>() == "scene.baseline");
            baseline!["nodes"]!.AsArray()[0]!["replies"]!.AsArray()[0]!["nextNodeId"] = "missing";
        });

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("unknown node", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_FormatVersionSix_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("manifest.json", manifest => manifest["formatVersion"] = 6);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("format version 6", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_LegacyFormatVersionFour_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("manifest.json", manifest => manifest["formatVersion"] = 4);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("format version 4", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_LegacyFormatVersionFive_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("manifest.json", manifest => manifest["formatVersion"] = 5);

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("format version 5", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ManifestMissingEventRulesSection_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("manifest.json", manifest => manifest.Remove("eventRules"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("eventRules", exception.Message, StringComparison.Ordinal);
        Assert.Equal("manifest.json", exception.SourceFile);
    }

    [Fact]
    public void Load_MissingEventRulesFile_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.DeleteFile("event-rules.json");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("event-rules.json", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("unknownType", "unknown condition type")]
    [InlineData("unknownField", "Unexpected 'milestoneId'")]
    [InlineData("danglingMilestone", "unknown milestone")]
    [InlineData("danglingCapability", "unknown capability")]
    [InlineData("danglingProgram", "unknown program")]
    [InlineData("danglingDiscovery", "unknown discovery")]
    [InlineData("danglingDialogue", "unknown dialogue entry")]
    public void Load_InvalidDialogueCondition_ThrowsContentLoadException(string caseName, string expectedMessage)
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative-dialogues.json", document =>
        {
            var baseline = document["dialogues"]!.AsArray()
                .Single(entry => entry!["id"]!.GetValue<string>() == "scene.baseline");
            var requirements = baseline!["requirements"]!;
            switch (caseName)
            {
                case "unknownType":
                    requirements["type"] = "unknown";
                    break;
                case "unknownField":
                    requirements["type"] = "dialogueEntryCompleted";
                    requirements["entryId"] = "topic.what-am-i";
                    break;
                case "danglingMilestone":
                    requirements["milestoneId"] = "tutorial.missing";
                    break;
                case "danglingCapability":
                    requirements["type"] = "capabilityAvailable";
                    requirements.AsObject().Remove("milestoneId");
                    requirements["capabilityId"] = "missing.capability";
                    break;
                case "danglingProgram":
                    requirements["type"] = "programOwned";
                    requirements.AsObject().Remove("milestoneId");
                    requirements["programId"] = "missing-program";
                    break;
                case "danglingDiscovery":
                    requirements["type"] = "discoveryRead";
                    requirements.AsObject().Remove("milestoneId");
                    requirements["discoveryId"] = "archive.missing";
                    break;
                case "danglingDialogue":
                    requirements["type"] = "dialogueEntryCompleted";
                    requirements.AsObject().Remove("milestoneId");
                    requirements["entryId"] = "topic.missing";
                    break;
            }
        });

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains(expectedMessage, exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Load_GuideEntryWithUnknownUnlock_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative-journal-guide-entries.json", document =>
            document["journalGuideEntries"]!.AsArray()[0]!["requiredUnlockIds"]!.AsArray()[0] = "unlocks.missing");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("unknown unlock", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_DuplicateUnlockId_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative-unlocks.json", document =>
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
        content.EditJson("narrative-discoveries.json", document =>
            document["discoveries"]!.AsArray()[0]!.AsObject().Remove("textTemplate"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("narrative-discoveries.json", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ServerMissingPortsFields_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        content.EditJson("servers.json", document =>
            document["servers"]!.AsArray()[0]!.AsObject().Remove("ports"));

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("servers.json", exception.Message, StringComparison.Ordinal);
    }
}

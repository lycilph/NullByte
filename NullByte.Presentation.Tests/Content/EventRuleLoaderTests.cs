using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor.Schema;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests.Content;

public sealed class EventRuleLoaderTests
{
    [Fact]
    public void Load_EventRulesSection_MapsRulesTriggersFiltersRequirementsAndEffects()
    {
        using var content = new TemporaryContent();
        var rules = $$"""
            {
              "rules": [
                {
                  "id": "custom.rule",
                  "milestone": true,
                  "trigger": {
                    "events": [
                      {
                        "event": "HackCompleted",
                        "filters": [
                          { "property": "succeeded", "operator": "equals", "value": true }
                        ]
                      },
                      {
                        "event": "ActivityStarted",
                        "filters": [
                          {
                            "property": "target",
                            "operator": "in",
                            "values": [ "study", "training", "companyWork" ]
                          }
                        ]
                      },
                      {
                        "event": "FileRead",
                        "filters": [
                          {
                            "property": "hostname",
                            "operator": "equals",
                            "value": "N00DLES",
                            "comparison": "ordinalIgnoreCase"
                          },
                          {
                            "property": "path",
                            "operator": "equals",
                            "value": "advert/new-cyberdeck.msg"
                          }
                        ]
                      }
                    ]
                  },
                  "requirements": { "type": "factionInvitationEligible" },
                  "lifetime": "run",
                  "repeatable": true,
                  "tutorialOnly": true,
                  "effects": [
                    { "type": "grantUnlock", "unlockId": "files.read" },
                    { "type": "logEntry", "entryId": "system.host-controls" },
                    { "type": "recordDiscovery", "discoveryId": "archive.project-profile" },
                    { "type": "queueDialogueScene", "entryId": "scene.baseline" },
                    { "type": "evaluateFactionInvitations" }
                  ]
                },
                {
                  "id": "custom.defaults",
                  "trigger": { "events": [ { "event": "StatusInspected" } ] },
                  "lifetime": "permanent",
                  "effects": []
                },
                {{MilestoneRulesJson()}}
              ]
            }
            """;
        WriteEventRules(content, rules);

        var setup = new ContentLoader().Load(content.Path);
        var rule = setup.Content.FindRule("custom.rule");
        Assert.NotNull(rule);
        Assert.True(rule!.Milestone);
        Assert.True(rule.Repeatable);
        Assert.True(rule.TutorialOnly);
        Assert.Equal(Lifetime.Run, rule.Lifetime);
        Assert.IsType<FactionInvitationEligibleCondition>(rule.Requirements);
        Assert.Equal(3, rule.Triggers.Length);

        Assert.Equal("HackCompleted", rule.Triggers[0].Event);
        var succeeded = Assert.Single(rule.Triggers[0].Filters);
        Assert.Equal("succeeded", succeeded.Property);
        Assert.Equal(RuleFilterOperator.Equals, succeeded.Operator);
        Assert.Equal(new RuleBooleanFilterValue(true), succeeded.Value);

        var targets = Assert.Single(rule.Triggers[1].Filters);
        Assert.Equal(RuleFilterOperator.In, targets.Operator);
        Assert.Null(targets.Value);
        Assert.Equal(
            ["study", "training", "companyWork"],
            targets.Values.Select(value => Assert.IsType<RuleStringFilterValue>(value).Value));

        var hostname = rule.Triggers[2].Filters[0];
        Assert.Equal(RuleStringComparison.OrdinalIgnoreCase, hostname.Comparison);
        Assert.Equal(new RuleStringFilterValue("N00DLES"), hostname.Value);
        Assert.Null(rule.Triggers[2].Filters[1].Comparison);

        Assert.Collection(
            rule.Effects,
            effect => Assert.Equal("files.read", Assert.IsType<NullByte.Core.Gameplay.EventRules.GrantUnlockEffect>(effect).UnlockId),
            effect => Assert.Equal("system.host-controls", Assert.IsType<LogEntryEffect>(effect).EntryId),
            effect => Assert.Equal("archive.project-profile", Assert.IsType<RecordDiscoveryEffect>(effect).DiscoveryId),
            effect => Assert.Equal("scene.baseline", Assert.IsType<QueueDialogueSceneEffect>(effect).EntryId),
            effect => Assert.IsType<EvaluateFactionInvitationsEffect>(effect));

        var defaults = setup.Content.FindRule("custom.defaults")!;
        Assert.False(defaults.Milestone);
        Assert.False(defaults.Repeatable);
        Assert.False(defaults.TutorialOnly);
        Assert.Equal(Lifetime.Permanent, defaults.Lifetime);
        Assert.Null(defaults.Requirements);
        Assert.Empty(defaults.Triggers.Single().Filters);
        Assert.Empty(defaults.Effects);
        Assert.Contains("custom.rule", setup.Content.MilestoneIds);
        Assert.DoesNotContain("custom.defaults", setup.Content.MilestoneIds);
    }

    [Fact]
    public void Load_CheckedInPack_LoadsAuthoredEventRulesFromManifest()
    {
        var setup = new ContentLoader().LoadDefault();

        Assert.Equal(31, setup.Content.Rules.Length);
        Assert.Contains(setup.Content.Rules, rule => rule.Id == TestRuleIds.StatusUsed && rule.Milestone);
        Assert.Contains(setup.Content.Rules, rule => rule.Id == TestRuleIds.ReadHardwareAdvertId);
        var factionRule = setup.Content.FindRule(TestRuleIds.EvaluateFactionInvitationsId)!;
        Assert.IsType<FactionInvitationEligibleCondition>(factionRule.Requirements);
        Assert.True(factionRule.Repeatable);
    }

    [Fact]
    public void Load_InvalidRuleFilters_ThrowsContentLoadExceptionWithRuleAndSourceFile()
    {
        using var content = new TemporaryContent();
        var filterCases = new (string RuleBody, string Expected)[]
        {
            (RuleJson("custom.bad", """{"events":[{"event":"MissingEvent"}]}"""), "unknown event 'MissingEvent'"),
            (RuleJson("custom.bad", """{"events":[{"event":"HackCompleted","filters":[{"property":"missing","operator":"equals","value":true}]}]}"""),
                "unknown filter property 'missing'"),
            (RuleJson("custom.bad", """{"events":[{"event":"HackCompleted","filters":[{"property":"succeeded","operator":"greaterThan","value":1}]}]}"""),
                "unsupported operator"),
            (RuleJson("custom.bad", """{"events":[{"event":"HackCompleted","filters":[{"property":"succeeded","operator":"equals","value":"true"}]}]}"""),
                "incompatible with property 'succeeded'"),
            (RuleJson("custom.bad", """{"events":[{"event":"ActivityStarted","filters":[{"property":"target","operator":"equals","value":"sleep"}]}]}"""),
                "not allowed for property 'target'"),
            (RuleJson("custom.bad", """{"events":[{"event":"HackCompleted","filters":[{"property":"succeeded","operator":"equals","value":true,"comparison":"ordinalIgnoreCase"}]}]}"""),
                "cannot specify a comparison")
        };

        foreach (var (ruleBody, expected) in filterCases)
        {
            WriteEventRules(content, $$"""{ "rules": [ {{ruleBody}}, {{MilestoneRulesJson()}} ] }""");
            var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));
            Assert.Contains(expected, exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("event-rules.json", exception.SourceFile);
        }
    }

    [Fact]
    public void Load_InvalidRuleFilterShape_ThrowsMappingErrorWithSourceFile()
    {
        using var content = new TemporaryContent();
        var cases = new (string RuleBody, string Expected)[]
        {
            (RuleJson("custom.bad", """{"events":[{"event":"ActivityStarted","filters":[{"property":"target","operator":"in","value":"study"}]}]}"""),
                "use 'values'"),
            (RuleJson("custom.bad", """{"events":[{"event":"ActivityStarted","filters":[{"property":"target","operator":"in","values":[]}]}]}"""),
                "at least one value"),
            (RuleJson("custom.bad", """{"events":[{"event":"HackCompleted","filters":[{"property":"succeeded","operator":"equals","comparison":"ordinal"}]}]}"""),
                "is required"),
            (RuleJson("custom.bad", """{"events":[{"event":"HackCompleted","filters":[{"property":"succeeded","operator":"equals","value":true,"comparison":"caseInsensitive"}]}]}"""),
                "Unknown string comparison"),
            (RuleJson("custom.bad", """{"events":[{"event":"HackCompleted","filters":[{"property":"succeeded","operator":"matches","value":true}]}]}"""),
                "Unknown filter operator"),
            (RuleJson("custom.bad", """{"events":[{"event":"HackCompleted","filters":[{"property":"succeeded","operator":"equals","value":null}]}]}"""),
                "is required")
        };

        foreach (var (ruleBody, expected) in cases)
        {
            WriteEventRules(content, $$"""{ "rules": [ {{ruleBody}}, {{MilestoneRulesJson()}} ] }""");
            var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));
            Assert.Contains(expected, exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("event-rules.json", exception.SourceFile);
        }
    }

    [Fact]
    public void Load_InvalidRuleEffects_ThrowsMappingOrValidationErrorWithSourceFile()
    {
        using var content = new TemporaryContent();
        var cases = new (string RuleBody, string Expected)[]
        {
            (RuleJson("custom.bad", """{"events":[{"event":"StatusInspected"}]}""", "run", """[{"type":"unknown"}]"""),
                "Unknown rule effect type"),
            (RuleJson("custom.bad", """{"events":[{"event":"StatusInspected"}]}""", "run", """[{"type":"grantUnlock"}]"""),
                "unlockId' is required"),
            (RuleJson("custom.bad", """{"events":[{"event":"StatusInspected"}]}""", "run",
                """[{"type":"evaluateFactionInvitations","unlockId":"files.read"}]"""),
                "Unexpected 'unlockId'"),
            (RuleJson("custom.bad", """{"events":[{"event":"StatusInspected"}]}""", "run", """[{"type":"grantUnlock","unlockId":"missing.unlock"}]"""),
                "unknown unlock 'missing.unlock'"),
            (RuleJson("custom.bad", """{"events":[{"event":"StatusInspected"}]}""", "run", """[{"type":"logEntry","entryId":"missing.entry"}]"""),
                "unknown narrative entry 'missing.entry'"),
            (RuleJson("custom.bad", """{"events":[{"event":"StatusInspected"}]}""", "run", """[{"type":"recordDiscovery","discoveryId":"missing.discovery"}]"""),
                "unknown discovery 'missing.discovery'"),
            (RuleJson("custom.bad", """{"events":[{"event":"StatusInspected"}]}""", "run", """[{"type":"queueDialogueScene","entryId":"missing.dialogue"}]"""),
                "unknown dialogue entry 'missing.dialogue'")
        };

        foreach (var (ruleBody, expected) in cases)
        {
            WriteEventRules(content, $$"""{ "rules": [ {{ruleBody}}, {{MilestoneRulesJson()}} ] }""");
            var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));
            Assert.Contains(expected, exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("event-rules.json", exception.SourceFile);
        }
    }

    [Fact]
    public void Load_InvalidRuleStructure_ThrowsContentLoadExceptionWithSourceFile()
    {
        using var content = new TemporaryContent();
        var cases = new (string RulesJson, string Expected)[]
        {
            ($$"""{ "rules": [ {{RuleJson("custom.bad", """{"events":[]}""")}}, {{MilestoneRulesJson()}} ] }""",
                "requires at least one event"),
            ($$"""{ "rules": [ {{RuleJson("custom.bad", """{"events":[{"event":"StatusInspected"}]}""", Lifetime: "forever")}}, {{MilestoneRulesJson()}} ] }""",
                "Lifetime"),
            ($$"""{ "rules": [ {{RuleJson("custom.bad", """{"events":[{"event":"StatusInspected"}]}""")}}, {{RuleJson("custom.bad", """{"events":[{"event":"StatusInspected"}]}""")}}, {{MilestoneRulesJson()}} ] }""",
                "Duplicate rule ID 'custom.bad'"),
            ($$"""{ "rules": [ {{RuleJson("custom.bad", """{"events":[{"event":"StatusInspected"}]}""", Requirements: """{"type":"unknownCondition"}""")}}, {{MilestoneRulesJson()}} ] }""",
                "Unknown condition type")
        };

        foreach (var (rulesJson, expected) in cases)
        {
            WriteEventRules(content, rulesJson);
            var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));
            Assert.Contains(expected, exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("event-rules.json", exception.SourceFile);
        }
    }

    [Fact]
    public void Load_RuleRequirementWithUnknownMilestone_ThrowsContentLoadException()
    {
        using var content = new TemporaryContent();
        var rule = RuleJson(
            "custom.bad",
            """{"events":[{"event":"StatusInspected"}]}""",
            Requirements: """{"type":"milestoneCompleted","milestoneId":"missing.milestone"}""");
        WriteEventRules(content, $$"""{ "rules": [ {{rule}}, {{MilestoneRulesJson()}} ] }""");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("unknown milestone 'missing.milestone'", exception.Message, StringComparison.Ordinal);
        Assert.Equal("event-rules.json", exception.SourceFile);
    }

    [Fact]
    public void Load_RuleEffectWithUnknownUnlock_CarriesDefinitionAndJsonPath()
    {
        using var content = new TemporaryContent();
        var rule = RuleJson(
            "custom.bad",
            """{"events":[{"event":"StatusInspected"}]}""",
            Effects: """[{"type":"grantUnlock","unlockId":"missing.unlock"}]""");
        WriteEventRules(content, $$"""{ "rules": [ {{rule}}, {{MilestoneRulesJson()}} ] }""");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Equal("content.reference.missing", exception.Code);
        Assert.Equal("custom.bad", exception.DefinitionId);
        Assert.Equal("/rules/0/effects/0/unlockId", exception.JsonPath);
        Assert.Equal("event-rules.json", exception.SourceFile);
    }

    [Fact]
    public void Load_InvalidRuleFilterOperator_CarriesDefinitionAndJsonPath()
    {
        using var content = new TemporaryContent();
        var rule = RuleJson(
            "custom.bad",
            """{"events":[{"event":"HackCompleted","filters":[{"property":"succeeded","operator":"matches","value":true}]}]}""");
        WriteEventRules(content, $$"""{ "rules": [ {{rule}}, {{MilestoneRulesJson()}} ] }""");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Equal("content.mapping", exception.Code);
        Assert.Equal("custom.bad", exception.DefinitionId);
        Assert.Equal("/rules/0/trigger/events/0/filters/0/operator", exception.JsonPath);
    }

    [Fact]
    public void Load_FactionConditionInDialogue_IsRejected()
    {
        using var content = new TemporaryContent();
        content.EditJson("narrative-dialogues.json", document =>
        {
            var baseline = document["dialogues"]!.AsArray()
                .Single(entry => entry!["id"]!.GetValue<string>() == "scene.baseline");
            baseline!["requirements"] = new System.Text.Json.Nodes.JsonObject
            {
                ["type"] = "factionInvitationEligible"
            };
        });

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().Load(content.Path));

        Assert.Contains("not allowed in Dialogue context", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ContentJsonSchemaCatalog_IncludesEventRulesSection()
    {
        var schema = ContentJsonSchemaCatalog.GetSchema("eventRules");

        Assert.NotNull(schema);
        Assert.Equal(ContentJsonSchemaKind.Object, schema!.Kind);
        Assert.Contains(schema.Properties, property => property.Name == "rules");
    }

    private static void WriteEventRules(TemporaryContent content, string rulesJson)
    {
        content.EditJson("manifest.json", manifest => manifest["eventRules"] = "event-rules.json");
        content.WriteFile("event-rules.json", rulesJson);
    }

    private static string RuleJson(
        string id,
        string trigger,
        string Lifetime = "run",
        string? Effects = null,
        string? Requirements = null) =>
        $$"""
        {
          "id": "{{id}}",
          "trigger": {{trigger}},
          {{(Requirements is null ? string.Empty : $$""" "requirements": {{Requirements}}, """)}}
          "lifetime": "{{Lifetime}}",
          "effects": {{Effects ?? "[]"}}
        }
        """;

    private static string MilestoneRulesJson() =>
        string.Join(
            ",\n",
            TestRuleIds.All.Select(id =>
                $$"""
                {
                  "id": "{{id}}",
                  "milestone": true,
                  "trigger": { "events": [ { "event": "StatusInspected" } ] },
                  "lifetime": "run",
                  "effects": []
                }
                """));
}

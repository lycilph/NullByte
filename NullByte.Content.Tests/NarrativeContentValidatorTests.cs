using NullByte.Content.Conditions;
using NullByte.Content.Narrative;
using NullByte.Content.Progression;
using NullByte.Content.Tests.Infrastructure;

namespace NullByte.Content.Tests;

public sealed class NarrativeContentValidatorTests
{
    private readonly NarrativeContentValidator validator = new();

    [Fact]
    public void Validate_ValidNarrativeContent_ReturnsNoErrors()
    {
        var (events, discoveries, dialogue, progression) = CreateValidContent();

        var errors = validator.Validate(events, discoveries, dialogue, progression);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_EventMessageContainsEscapedNewline_ReturnsFormattingError()
    {
        var (events, discoveries, dialogue, progression) = CreateValidContent();
        events = events with
        {
            Events = [events.Events![0]! with { Message = "Line one\\nLine two" }]
        };

        var errors = validator.Validate(events, discoveries, dialogue, progression);

        Assert.Contains(errors, error =>
            error.Code == "narrative.event.message.newline.invalid" &&
            error.Path == "events[0].message");
    }

    [Fact]
    public void Validate_EventReferencesUnknownMilestone_ReturnsReferenceError()
    {
        var (events, discoveries, dialogue, progression) = CreateValidContent();
        events = events with
        {
            Events = [events.Events![0]! with { MilestoneId = "missing.milestone" }]
        };

        var errors = validator.Validate(events, discoveries, dialogue, progression);

        Assert.Contains(errors, error =>
            error.Code == "narrative.milestone.unknown" &&
            error.Path == "events[0].milestoneId");
    }

    [Fact]
    public void Validate_DuplicateIdAcrossEventAndDiscovery_ReturnsDuplicateIdError()
    {
        var (events, discoveries, dialogue, progression) = CreateValidContent();
        discoveries = discoveries with
        {
            Discoveries = [discoveries.Discoveries![0]! with { Id = events.Events![0]!.Id }]
        };

        var errors = validator.Validate(events, discoveries, dialogue, progression);

        Assert.Contains(errors, error =>
            error.Code == "narrative.id.duplicate" &&
            error.Path == "discoveries[0].id");
    }

    [Fact]
    public void Validate_SceneWithoutPendingNotice_ReturnsRequiredNoticeError()
    {
        var (events, discoveries, dialogue, progression) = CreateValidContent();
        dialogue = dialogue with
        {
            Entries = [dialogue.Entries![0]! with { Kind = "scene", PendingNotice = null }]
        };

        var errors = validator.Validate(events, discoveries, dialogue, progression);

        Assert.Contains(errors, error =>
            error.Code == "narrative.dialogue.notice.required" &&
            error.Path == "entries[0].pendingNotice");
    }

    [Fact]
    public void Validate_DialogueReplyWithUnknownTarget_ReturnsTargetError()
    {
        var (events, discoveries, dialogue, progression) = CreateValidContent();
        var entry = dialogue.Entries![0]!;
        var root = entry.Nodes![0]!;
        dialogue = dialogue with
        {
            Entries =
            [
                entry with
                {
                    Nodes =
                    [
                        root with
                        {
                            Replies = [new DialogueReplyDefinition { Id = "continue", Text = "Continue", NextNodeId = "missing" }]
                        }
                    ]
                }
            ]
        };

        var errors = validator.Validate(events, discoveries, dialogue, progression);

        Assert.Contains(errors, error =>
            error.Code == "narrative.dialogue.reply.target.unknown" &&
            error.Path == "entries[0].nodes[0].replies[0].nextNodeId");
    }

    [Fact]
    public void Validate_DialogueConditionReferencesUnknownDiscovery_ReturnsReferenceError()
    {
        var (events, discoveries, dialogue, progression) = CreateValidContent();
        dialogue = dialogue with
        {
            Entries =
            [
                dialogue.Entries![0]! with
                {
                    Requirements = new DiscoveryReadConditionDefinition { DiscoveryId = "missing.discovery" }
                }
            ]
        };

        var errors = validator.Validate(events, discoveries, dialogue, progression);

        Assert.Contains(errors, error =>
            error.Code == "narrative.discovery.unknown" &&
            error.Path == "entries[0].requirements.discoveryId");
    }

    [Fact]
    public void Validate_DiscoveryPathsDifferingOnlyByCase_AreDistinct()
    {
        var (events, discoveries, dialogue, progression) = CreateValidContent();
        var discovery = discoveries.Discoveries![0]!;
        discoveries = discoveries with
        {
            Discoveries =
            [
                discovery with { Id = "archive.profile.lower", Path = "etc/profile.txt" },
                discovery with { Id = "archive.profile.upper", Path = "etc/Profile.txt" }
            ]
        };

        var errors = validator.Validate(events, discoveries, dialogue, progression);

        Assert.DoesNotContain(errors, error => error.Code == "narrative.discovery.file.duplicate");
    }

    [Fact]
    public void Validate_NullDiscoveryAndDialogueIds_ReturnsValidationErrors()
    {
        var (events, discoveries, dialogue, progression) = CreateValidContent();
        discoveries = discoveries with
        {
            Discoveries = [discoveries.Discoveries![0]! with { Id = null! }]
        };
        dialogue = dialogue with
        {
            Entries = [dialogue.Entries![0]! with { Id = null! }]
        };

        var errors = validator.Validate(events, discoveries, dialogue, progression);

        Assert.Contains(errors, error => error.Code == "narrative.id.required");
    }

    [Fact]
    public void Validate_DiscoveryPathEscapesVirtualRoot_ReturnsInvalidPathError()
    {
        var (events, discoveries, dialogue, progression) = CreateValidContent();
        discoveries = discoveries with
        {
            Discoveries = [discoveries.Discoveries![0]! with { Path = "../outside.txt" }]
        };

        var errors = validator.Validate(events, discoveries, dialogue, progression);

        Assert.Contains(errors, error =>
            error.Code == "narrative.discovery.path.invalid" &&
            error.Path == "discoveries[0].path");
    }

    private static (
        NarrativeEventContentDefinition Events,
        DiscoveryContentDefinition Discoveries,
        DialogueContentDefinition Dialogue,
        ProgressionContentDefinition Progression) CreateValidContent()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Programs = [ProgressionContentFactory.CreateProgram()]
        };
        var events = new NarrativeEventContentDefinition
        {
            Events =
            [
                new NarrativeEventDefinition
                {
                    Id = "system.first-hack",
                    Act = "initialization",
                    Category = "network",
                    FactId = "server.hack-completed",
                    MilestoneId = "tutorial.scan",
                    Message = "Operation completed: {targetHostname}"
                }
            ]
        };
        var discoveries = new DiscoveryContentDefinition
        {
            Discoveries =
            [
                new DiscoveryDefinition
                {
                    Id = "archive.profile",
                    Hostname = "n00dles",
                    Path = "etc/archive/profile.cfg",
                    Requirement = "optional",
                    Message = "Recovered profile.",
                    FileContent = "[profile]\nname=NB-0001"
                }
            ]
        };
        var dialogue = new DialogueContentDefinition
        {
            Entries =
            [
                new DialogueEntryDefinition
                {
                    Id = "system.identity",
                    Kind = "topic",
                    Act = "understanding",
                    Category = "identity",
                    Title = "Identity",
                    RootNodeId = "root",
                    Nodes =
                    [
                        new DialogueNodeDefinition
                        {
                            Id = "root",
                            Text = "What are you?",
                            Replies = [],
                            Additions = []
                        }
                    ]
                }
            ]
        };

        return (events, discoveries, dialogue, progression);
    }
}

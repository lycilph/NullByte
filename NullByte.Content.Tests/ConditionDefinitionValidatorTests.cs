using NullByte.Content.Conditions;
using NullByte.Content.Tests.Infrastructure;
using System.Text.Json;

namespace NullByte.Content.Tests;

public sealed class ConditionDefinitionValidatorTests
{
    private readonly ConditionDefinitionValidator _validator = new();

    [Fact]
    public void Validate_ValidCapabilityCondition_ReturnsNoErrors()
    {
        var condition = ConditionDefinitionFactory.CreateCapabilityAvailable();

        var errors = _validator.Validate(condition);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_ValidMilestoneCondition_ReturnsNoErrors()
    {
        var condition = ConditionDefinitionFactory.CreateMilestoneCompleted();

        var errors = _validator.Validate(condition);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_ValidNestedComposition_ReturnsNoErrors()
    {
        var condition = ConditionDefinitionFactory.CreateAllOf(
            ConditionDefinitionFactory.CreateCapabilityAvailable(),
            new NotConditionDefinition
            {
                Condition = ConditionDefinitionFactory.CreateAnyOf(
                    ConditionDefinitionFactory.CreateMilestoneCompleted(),
                    ConditionDefinitionFactory.CreateCapabilityAvailable("programs.install"))
            });

        var errors = _validator.Validate(condition);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_ConditionNestingExceedsMaximumDepth_ReturnsDepthError()
    {
        ConditionDefinition condition = ConditionDefinitionFactory.CreateCapabilityAvailable();
        for (var index = 0; index <= ConditionDefinitionValidator.MaximumNestingDepth; index++)
            condition = new NotConditionDefinition { Condition = condition };

        var errors = _validator.Validate(condition);

        Assert.Contains(errors, error =>
            error.Code == "condition.depth.exceeded" &&
            error.Message.Contains(ConditionDefinitionValidator.MaximumNestingDepth.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_ValidNarrativeConditionTypes_ReturnsNoErrors()
    {
        var conditions = new ConditionDefinition[]
        {
            new ProgramOwnedConditionDefinition { ProgramId = "program.nuke" },
            new DiscoveryReadConditionDefinition { DiscoveryId = "archive.profile" },
            new DialogueEntryCompletedConditionDefinition { EntryId = "system.identity" },
            new DialogueChoiceRecordedConditionDefinition { EntryId = "system.identity", ReplyId = "accept" }
        };

        foreach (var condition in conditions)
            Assert.Empty(_validator.Validate(condition));
    }

    [Fact]
    public void Validate_EmptyAllOf_ReturnsChildrenRequiredError()
    {
        var condition = new AllOfConditionDefinition();

        var errors = _validator.Validate(condition);

        Assert.Contains(errors, error => error.Code == "condition.children.required");
    }

    [Fact]
    public void Validate_EmptyAnyOf_ReturnsChildrenRequiredError()
    {
        var condition = new AnyOfConditionDefinition();

        var errors = _validator.Validate(condition);

        Assert.Contains(errors, error => error.Code == "condition.children.required");
    }

    [Fact]
    public void Validate_NullChild_ReturnsConditionRequiredError()
    {
        var condition = ConditionDefinitionFactory.CreateAllOf(
            ConditionDefinitionFactory.CreateCapabilityAvailable(),
            null);

        var errors = _validator.Validate(condition);

        Assert.Contains(errors, error =>
            error.Code == "condition.required" &&
            error.Path == "$.conditions[1]");
    }

    [Fact]
    public void Validate_NotWithoutChild_ReturnsConditionRequiredError()
    {
        var condition = new NotConditionDefinition();

        var errors = _validator.Validate(condition);

        Assert.Contains(errors, error =>
            error.Code == "condition.required" &&
            error.Path == "$.condition");
    }

    [Fact]
    public void Validate_MissingCapabilityId_ReturnsReferenceRequiredError()
    {
        var condition = ConditionDefinitionFactory.CreateCapabilityAvailable(" ");

        var errors = _validator.Validate(condition);

        Assert.Contains(errors, error =>
            error.Code == "condition.reference.required" &&
            error.Path == "$.capabilityId");
    }

    [Fact]
    public void Validate_MissingMilestoneId_ReturnsReferenceRequiredError()
    {
        var condition = ConditionDefinitionFactory.CreateMilestoneCompleted("");

        var errors = _validator.Validate(condition);

        Assert.Contains(errors, error =>
            error.Code == "condition.reference.required" &&
            error.Path == "$.milestoneId");
    }

    [Fact]
    public void Validate_NullAllOfChildren_ReturnsChildrenRequiredError()
    {
        var condition = new AllOfConditionDefinition { Conditions = null };

        var errors = _validator.Validate(condition);

        Assert.Contains(errors, error =>
            error.Code == "condition.children.required" &&
            error.Path == "$.conditions");
    }

    [Fact]
    public void Validate_NullAnyOfChildren_ReturnsChildrenRequiredError()
    {
        var condition = new AnyOfConditionDefinition { Conditions = null };

        var errors = _validator.Validate(condition);

        Assert.Contains(errors, error =>
            error.Code == "condition.children.required" &&
            error.Path == "$.conditions");
    }

    [Fact]
    public void Validate_NullRoot_ReturnsConditionRequiredError()
    {
        var errors = _validator.Validate(null);

        Assert.Contains(errors, error =>
            error.Code == "condition.required" &&
            error.Path == "$");
    }

    [Fact]
    public void Serialize_ConditionTree_PreservesPolymorphicTypes()
    {
        ConditionDefinition condition = ConditionDefinitionFactory.CreateAllOf(
            ConditionDefinitionFactory.CreateCapabilityAvailable(),
            ConditionDefinitionFactory.CreateMilestoneCompleted(),
            new ProgramOwnedConditionDefinition { ProgramId = "program.nuke" },
            new DiscoveryReadConditionDefinition { DiscoveryId = "archive.profile" },
            new DialogueEntryCompletedConditionDefinition { EntryId = "system.identity" },
            new DialogueChoiceRecordedConditionDefinition { EntryId = "system.identity", ReplyId = "accept" });

        var json = JsonSerializer.Serialize(condition);

        var deserialized = JsonSerializer.Deserialize<ConditionDefinition>(json);
        Assert.NotNull(deserialized);

        var roundTrippedJson = JsonSerializer.Serialize(deserialized);
        Assert.Equal(json, roundTrippedJson);
    }
}

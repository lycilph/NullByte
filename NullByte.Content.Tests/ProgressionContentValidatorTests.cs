using NullByte.Content.Conditions;
using NullByte.Content.Facts;
using System.Text.Json;
using NullByte.Content.Progression;
using NullByte.Content.Tests.Infrastructure;

namespace NullByte.Content.Tests;

public sealed class ProgressionContentValidatorTests
{
    private readonly ProgressionContentValidator _validator = new();

    [Fact]
    public void Validate_ValidProgression_ReturnsNoErrors()
    {
        var progression = ProgressionContentFactory.CreateProgression();

        var errors = _validator.Validate(progression);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_ValidMilestoneUnlockCondition_ReturnsNoErrors()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Capabilities =
            [
                ProgressionContentFactory.CreateCapability(
                    unlockCondition: new AllOfConditionDefinition
                    {
                        Conditions =
                        [
                            new MilestoneCompletedConditionDefinition { MilestoneId = "tutorial.scan" },
                            new NotConditionDefinition
                            {
                                Condition = new AnyOfConditionDefinition
                                {
                                    Conditions =
                                    [
                                        new MilestoneCompletedConditionDefinition { MilestoneId = "tutorial.other" }
                                    ]
                                }
                            }
                        ]
                    })
            ],
            Milestones =
            [
                ProgressionContentFactory.CreateMilestone(),
                ProgressionContentFactory.CreateMilestone("tutorial.other", "network.other.completed")
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_DuplicateIdsAcrossDefinitionKinds_ReturnsDuplicateIdError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Systems = [ProgressionContentFactory.CreateSystem("network.scan")]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.id.duplicate" &&
            error.Path == "systems[0].id");
    }

    [Fact]
    public void Validate_MissingDefinitionId_ReturnsRequiredIdError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Capabilities = [ProgressionContentFactory.CreateCapability("")]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.id.required" &&
            error.Path == "capabilities[0].id");
    }

    [Fact]
    public void Validate_MissingDefinitionName_ReturnsRequiredNameError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Milestones = [ProgressionContentFactory.CreateMilestone() with { Name = " " }]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.name.required" &&
            error.Path == "milestones[0].name");
    }

    [Fact]
    public void Validate_MissingMilestoneFactId_ReturnsRequiredFactIdError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Milestones = [ProgressionContentFactory.CreateMilestone(factId: "")]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.fact.required" &&
            error.Path == "milestones[0].factId");
    }

    [Fact]
    public void Validate_MilestoneWithKnownCapabilityGrant_ReturnsNoErrors()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Milestones =
            [
                ProgressionContentFactory.CreateMilestone() with
                {
                    GrantedCapabilityIds = ["network.scan"]
                }
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_MilestoneWithUnknownCapabilityGrant_ReturnsUnknownCapabilityError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Milestones =
            [
                ProgressionContentFactory.CreateMilestone() with
                {
                    GrantedCapabilityIds = ["missing"]
                }
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.capability.unknown" &&
            error.Path == "milestones[0].grantedCapabilityIds[0]");
    }

    [Fact]
    public void Validate_MilestoneWithInvalidFactFilter_ReturnsFilterValidationErrors()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Milestones =
            [
                ProgressionContentFactory.CreateMilestone() with
                {
                    Filters =
                    [
                        new FactPayloadFilterDefinition
                        {
                            Field = " ",
                            Operator = "approx",
                            Value = JsonSerializer.SerializeToElement(true)
                        }
                    ]
                }
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error => error.Code == "progression.fact.filter.field.required");
        Assert.Contains(errors, error => error.Code == "progression.fact.filter.operator.invalid");
    }

    [Fact]
    public void Validate_UnknownMilestoneReference_ReturnsUnknownMilestoneError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Capabilities =
            [
                ProgressionContentFactory.CreateCapability(
                    unlockCondition: new MilestoneCompletedConditionDefinition { MilestoneId = "missing" })
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.milestone.unknown" &&
            error.Path == "capabilities[0].unlockCondition.milestoneId");
    }

    [Fact]
    public void Validate_CapabilityReferenceInUnlockCondition_ReturnsNotAllowedError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Capabilities =
            [
                ProgressionContentFactory.CreateCapability(
                    unlockCondition: new CapabilityAvailableConditionDefinition { CapabilityId = "network.scan" })
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.condition.type.notAllowed" &&
            error.Path == "capabilities[0].unlockCondition");
    }

    [Fact]
    public void Validate_UnknownSystemCapabilityReference_ReturnsUnknownCapabilityError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Systems = [ProgressionContentFactory.CreateSystem("network", "missing")]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.capability.unknown" &&
            error.Path == "systems[0].capabilityIds[0]");
    }

    [Fact]
    public void Validate_DuplicateSystemCapabilityReference_ReturnsDuplicateReferenceError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Systems = [ProgressionContentFactory.CreateSystem("network", "network.scan", "network.scan")]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.reference.duplicate" &&
            error.Path == "systems[0].capabilityIds[1]");
    }

    [Fact]
    public void Validate_MissingSystemCapabilityReference_ReturnsRequiredReferenceError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Systems = [ProgressionContentFactory.CreateSystem("network", " ")]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.reference.required" &&
            error.Path == "systems[0].capabilityIds[0]");
    }

    [Fact]
    public void Validate_NullDefinition_ReturnsDefinitionRequiredError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Capabilities = [null!]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.definition.required" &&
            error.Path == "capabilities[0]");
    }

    [Fact]
    public void Validate_ProgramWithCapabilityGrant_ReturnsNoErrors()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Programs = [ProgressionContentFactory.CreateProgram()]
        };

        var errors = _validator.Validate(progression);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_ProgramWithPurchaseCondition_ReturnsNoErrors()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Programs =
            [
                ProgressionContentFactory.CreateProgram() with
                {
                    PurchaseCondition = new AllOfConditionDefinition
                    {
                        Conditions =
                        [
                            new CapabilityAvailableConditionDefinition { CapabilityId = "network.scan" },
                            new MilestoneCompletedConditionDefinition { MilestoneId = "tutorial.scan" }
                        ]
                    }
                }
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_ProgramOwnedConditionWithKnownProgram_ReturnsNoErrors()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Programs = [ProgressionContentFactory.CreateProgram()],
            Capabilities =
            [
                ProgressionContentFactory.CreateCapability(
                    unlockCondition: new ProgramOwnedConditionDefinition { ProgramId = "program.scan" })
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_ProgramOwnedConditionWithUnknownProgram_ReturnsUnknownProgramError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Capabilities =
            [
                ProgressionContentFactory.CreateCapability(
                    unlockCondition: new ProgramOwnedConditionDefinition { ProgramId = "program.missing" })
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.program.unknown" &&
            error.Path == "capabilities[0].unlockCondition.programId");
    }

    [Fact]
    public void Validate_DiscoveryConditionInProgression_ReturnsNotAllowedError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Capabilities =
            [
                ProgressionContentFactory.CreateCapability(
                    unlockCondition: new DiscoveryReadConditionDefinition { DiscoveryId = "archive.profile" })
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.condition.type.notAllowed" &&
            error.Path == "capabilities[0].unlockCondition");
    }

    [Fact]
    public void Validate_ProgramWithNegativePrice_ReturnsInvalidPriceError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Programs = [ProgressionContentFactory.CreateProgram() with { Price = -1 }]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.program.price.invalid" &&
            error.Path == "programs[0].price");
    }

    [Fact]
    public void Validate_ProgramWithoutCapabilityGrants_ReturnsGrantRequiredError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Programs = [ProgressionContentFactory.CreateProgram() with { GrantedCapabilityIds = [] }]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.capability.grant.required" &&
            error.Path == "programs[0].grantedCapabilityIds");
    }

    [Fact]
    public void Validate_ProgramWithUnknownCapabilityGrant_ReturnsUnknownCapabilityError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Programs = [ProgressionContentFactory.CreateProgram("program.unknown", "missing")]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.capability.unknown" &&
            error.Path == "programs[0].grantedCapabilityIds[0]");
    }

    [Fact]
    public void Validate_ProgramWithDuplicateCapabilityGrant_ReturnsDuplicateReferenceError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Programs = [ProgressionContentFactory.CreateProgram("program.duplicate", "network.scan", "network.scan")]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.reference.duplicate" &&
            error.Path == "programs[0].grantedCapabilityIds[1]");
    }

    [Fact]
    public void Validate_ProgramWithUnknownPurchaseConditionCapability_ReturnsUnknownCapabilityError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Programs =
            [
                ProgressionContentFactory.CreateProgram() with
                {
                    PurchaseCondition = new CapabilityAvailableConditionDefinition { CapabilityId = "missing" }
                }
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.capability.unknown" &&
            error.Path == "programs[0].purchaseCondition.capabilityId");
    }

    [Fact]
    public void Validate_ProgramWithUnknownPurchaseConditionMilestone_ReturnsUnknownMilestoneError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Programs =
            [
                ProgressionContentFactory.CreateProgram() with
                {
                    PurchaseCondition = new MilestoneCompletedConditionDefinition { MilestoneId = "missing" }
                }
            ]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.milestone.unknown" &&
            error.Path == "programs[0].purchaseCondition.milestoneId");
    }

    [Fact]
    public void Validate_ProgramIdDuplicatingCapabilityId_ReturnsDuplicateIdError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Programs = [ProgressionContentFactory.CreateProgram("network.scan")]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.id.duplicate" &&
            error.Path == "programs[0].id");
    }

    [Fact]
    public void Validate_NullDefinitionCollections_ReturnsCollectionRequiredErrors()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Capabilities = null,
            Systems = null,
            Milestones = null,
            Programs = null
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error => error.Code == "progression.collection.required" && error.Path == "capabilities");
        Assert.Contains(errors, error => error.Code == "progression.collection.required" && error.Path == "systems");
        Assert.Contains(errors, error => error.Code == "progression.collection.required" && error.Path == "milestones");
        Assert.Contains(errors, error => error.Code == "progression.collection.required" && error.Path == "programs");
    }

    [Fact]
    public void Validate_NullSystemCapabilityCollection_ReturnsCollectionRequiredError()
    {
        var progression = ProgressionContentFactory.CreateProgression() with
        {
            Systems = [ProgressionContentFactory.CreateSystem() with { CapabilityIds = null }]
        };

        var errors = _validator.Validate(progression);

        Assert.Contains(errors, error =>
            error.Code == "progression.collection.required" &&
            error.Path == "systems[0].capabilityIds");
    }

    [Fact]
    public void Validate_NullProgression_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _validator.Validate(null!));
    }
}

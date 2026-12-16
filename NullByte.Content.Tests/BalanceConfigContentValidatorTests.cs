using NullByte.Content.Balance;

namespace NullByte.Content.Tests;

public sealed class BalanceConfigContentValidatorTests
{
    private readonly BalanceConfigContentValidator _validator = new();

    [Fact]
    public void Validate_EmptyDefinition_ReturnsBalanceValueRequiredCode()
    {
        var errors = _validator.Validate(new BalanceConfigContentDefinition());

        Assert.Contains(errors, error => error.Code == "balance.value.required");
    }

    [Fact]
    public void Validate_EmptyValueName_ReturnsBalanceValueNameRequiredCode()
    {
        var definition = new BalanceConfigContentDefinition { [""] = 1 };

        var errors = _validator.Validate(definition);

        Assert.Contains(errors, error =>
            error.Code == "balance.value.name.required" && error.Path == "balance");
    }

    [Fact]
    public void Validate_UnknownValueName_ReturnsBalanceValueUnknownCode()
    {
        var definition = new BalanceConfigContentDefinition { ["bogusValue"] = 1 };

        var errors = _validator.Validate(definition);

        Assert.Contains(errors, error =>
            error.Code == "balance.value.unknown" && error.Path == "bogusValue");
    }

    [Fact]
    public void Validate_NegativeValue_ReturnsValueNonNegativeCode()
    {
        var definition = new BalanceConfigContentDefinition { ["hackChanceSkillFactor"] = -1 };

        var errors = _validator.Validate(definition);

        Assert.Contains(errors, error =>
            error.Code == "value.nonNegative" && error.Path == "hackChanceSkillFactor");
    }
}

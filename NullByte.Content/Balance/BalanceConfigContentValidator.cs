namespace NullByte.Content.Balance;

/// <summary>Validates the basic shape and numeric safety of authored balance values.</summary>
public sealed class BalanceConfigContentValidator
{
    public IReadOnlyList<BalanceContentValidationError> Validate(BalanceConfigContentDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        List<BalanceContentValidationError> errors = [];

        if (definition.Count == 0)
            errors.Add(new BalanceContentValidationError("balance", "At least one balance value is required."));

        foreach (var (name, value) in definition)
        {
            if (string.IsNullOrWhiteSpace(name))
                errors.Add(new BalanceContentValidationError("balance", "Balance value names must not be empty."));
            if (!double.IsFinite(value) || value < 0)
                errors.Add(new BalanceContentValidationError(name, "Balance values must be finite and non-negative."));
        }

        return errors;
    }
}

public sealed record BalanceContentValidationError(string Path, string Message);

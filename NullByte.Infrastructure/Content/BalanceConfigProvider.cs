using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using NullByte.Core.Gameplay;
using NullByte.Domain.Gameplay;

namespace NullByte.Infrastructure.Content;

/// <summary>Loads and validates the balance configuration referenced by the content manifest.</summary>
public sealed class BalanceConfigProvider : IBalanceConfigProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private readonly string manifestPath;

    public BalanceConfigProvider()
        : this(Path.Combine(AppContext.BaseDirectory, "Content", "manifest.json"))
    {
    }

    public BalanceConfigProvider(string manifestPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
        this.manifestPath = Path.GetFullPath(manifestPath);
    }

    public BalanceConfig Load()
    {
        var contentPath = ResolveContentPath();
        using var document = JsonDocument.Parse(File.ReadAllText(contentPath));
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("The balance content must be a JSON object.");

        var properties = typeof(BalanceConfig).GetProperties(BindingFlags.Instance | BindingFlags.Public);
        foreach (var property in properties)
        {
            var jsonName = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
            if (!document.RootElement.TryGetProperty(jsonName, out _))
                throw new InvalidDataException($"The balance content is missing required value '{jsonName}'.");
        }

        var balance = JsonSerializer.Deserialize<BalanceConfig>(document.RootElement.GetRawText(), JsonOptions)
            ?? throw new InvalidDataException("The balance content is empty.");

        Validate(balance);
        return balance;
    }

    private string ResolveContentPath()
    {
        using var stream = File.OpenRead(manifestPath);
        using var document = JsonDocument.Parse(stream);

        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("balance", out var property) ||
            property.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(property.GetString()))
        {
            throw new InvalidDataException(
                $"The content manifest '{manifestPath}' must declare a non-empty 'balance' file.");
        }

        var relativePath = property.GetString()!;
        if (Path.IsPathRooted(relativePath))
            throw new InvalidDataException("The 'balance' manifest entry must be a relative path.");

        var directory = Path.GetDirectoryName(manifestPath)!;
        var path = Path.GetFullPath(Path.Combine(directory, relativePath));
        var prefix = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The 'balance' manifest entry must resolve within the content directory.");

        return path;
    }

    private static void Validate(BalanceConfig balance)
    {
        foreach (var property in typeof(BalanceConfig).GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            var value = property.GetValue(balance);
            if (value is double number && (!double.IsFinite(number) || number < 0))
                throw new InvalidDataException($"Balance value '{property.Name}' must be finite and non-negative.");
            if (value is int integer && integer <= 0)
                throw new InvalidDataException($"Balance value '{property.Name}' must be positive.");
        }

        var positiveValues = new[]
        {
            balance.HackBalanceFactor,
            balance.HackDifficultyFactor,
            balance.HackDifficultyBase,
            balance.HackSkillBase,
            balance.SkillLogarithmMultiplier,
            balance.SkillExperienceOffset,
            balance.SkillLevelOffset,
            balance.BotnetProductionPerLevel,
            balance.BotnetRamProductionBase,
            balance.BotnetNodeCostGrowth,
            balance.BotnetLevelCostGrowth,
            balance.BotnetRamCostGrowth,
            balance.BotnetCoreCostGrowth,
            balance.CrimeSkillDivisor,
            balance.JobReputationSkillDivisor
        };

        if (positiveValues.Any(value => value <= 0))
            throw new InvalidDataException("Balance divisors, growth bases and formula denominators must be positive.");
    }
}

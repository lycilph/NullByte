using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Formulas;

namespace NullByte.Tools.Balance;

/// <summary>
/// Compares NullByte's production crime formulas with a fixed Bitburner reference model.
/// All outputs are expected values; no random crime rolls are performed.
/// </summary>
public sealed class CrimeComparisonAnalyzer
{
    private readonly ActivityFormulas activityFormulas;
    private readonly SkillFormulas skillFormulas;
    private readonly ActivityCatalog catalog;

    public CrimeComparisonAnalyzer(BalanceConfig balance, ActivityCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(balance);
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        activityFormulas = new ActivityFormulas(balance);
        skillFormulas = new SkillFormulas(balance);
    }

    public CrimeComparisonResult Compare(string crimeName, CrimeSkillProfile profile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(crimeName);
        ArgumentNullException.ThrowIfNull(profile);

        var nullByteCrime = catalog.Crimes.FirstOrDefault(crime =>
            crime.Name.Equals(crimeName, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"NullByte has no crime named '{crimeName}'.", nameof(crimeName));

        var bitburnerCrime = BitburnerCrimeReference.Crimes.FirstOrDefault(crime =>
            crime.Name.Equals(crimeName, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Bitburner reference has no crime named '{crimeName}'.", nameof(crimeName));

        var skills = CreatePlayerSkills(profile);
        var nullByteChance = activityFormulas.CalculateCrimeSuccessChance(nullByteCrime, skills);
        var nullByteSuccess = activityFormulas.CalculateCrimeRewards(nullByteCrime, ActivityMode.Focused, succeeded: true);
        var nullByteFailure = activityFormulas.CalculateCrimeRewards(nullByteCrime, ActivityMode.Focused, succeeded: false);
        var nullByteExperience = Enum.GetValues<SkillKind>().Sum(skill =>
            nullByteChance * nullByteSuccess.Experience.GetValueOrDefault(skill)
            + (1 - nullByteChance) * nullByteFailure.Experience.GetValueOrDefault(skill));

        var bitburnerChance = CalculateBitburnerSuccessChance(bitburnerCrime, profile);
        var bitburnerExperience = bitburnerCrime.Experience.Values.Sum(amount =>
            amount * (bitburnerChance + (1 - bitburnerChance) * 0.25));

        return new CrimeComparisonResult(
            crimeName,
            profile,
            new CrimeBalanceOutcome(
                nullByteChance,
                nullByteChance * nullByteSuccess.Money / nullByteCrime.DurationSeconds,
                nullByteExperience / nullByteCrime.DurationSeconds),
            new CrimeBalanceOutcome(
                bitburnerChance,
                bitburnerChance * bitburnerCrime.Money / bitburnerCrime.DurationSeconds,
                bitburnerExperience / bitburnerCrime.DurationSeconds));
    }

    public static double CalculateBitburnerSuccessChance(
        BitburnerCrimeDefinition crime,
        CrimeSkillProfile profile)
    {
        ArgumentNullException.ThrowIfNull(crime);
        ArgumentNullException.ThrowIfNull(profile);

        var weightedSkill = crime.SuccessWeights.Sum(entry =>
            profile.GetLevel(entry.Key) * entry.Value);

        // Baseline deliberately excludes intelligence, player multipliers and BitNode multipliers.
        return Math.Clamp(
            weightedSkill / BitburnerCrimeReference.MaximumSkillLevel / crime.Difficulty,
            0,
            1);
    }

    private PlayerSkills CreatePlayerSkills(CrimeSkillProfile profile)
    {
        var skills = new PlayerSkills();

        foreach (var skill in Enum.GetValues<SkillKind>())
        {
            var level = profile.GetLevel(skill);
            if (level < 1)
                throw new ArgumentOutOfRangeException(nameof(profile), "Skill levels must be at least one.");

            if (level > 1)
                skills.AddExperience(skill, skillFormulas.CalculateExperienceForLevel(skill, level));
        }

        return skills;
    }
}

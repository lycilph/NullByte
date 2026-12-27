using NullByte.Core.Content;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Companies;

public sealed record SnapshotCompany(
    string Id,
    double Reputation,
    bool IsEmployed,
    string RankId);

public sealed record SnapshotCompanies(ImmutableArray<SnapshotCompany> Companies);

internal sealed class CompanyState : ICompanyStateView
{
    private readonly Dictionary<string, double> reputation = new(StringComparer.OrdinalIgnoreCase);
    private string? employedCompanyId;
    private string? employedRankId;

    public string? EmployedCompanyId => employedCompanyId;

    public string? EmployedRankId => employedRankId;

    public bool IsEmployedAt(string companyId) =>
        employedCompanyId is not null &&
        string.Equals(employedCompanyId, companyId, StringComparison.OrdinalIgnoreCase);

    public double GetReputation(string companyId) => reputation.GetValueOrDefault(companyId);

    public void Employ(string companyId, string rankId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(rankId);
        employedCompanyId = companyId;
        employedRankId = rankId;
    }

    public void Promote(string rankId)
    {
        if (employedCompanyId is null)
            throw new InvalidOperationException("Cannot promote an unemployed player.");
        ArgumentException.ThrowIfNullOrWhiteSpace(rankId);
        employedRankId = rankId;
    }

    public void AddReputation(string companyId, double amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
        if (!double.IsFinite(amount) || amount < 0d)
            throw new ArgumentOutOfRangeException(nameof(amount), "Company reputation must be finite and non-negative.");
        reputation[companyId] = GetReputation(companyId) + amount;
    }

    internal static void ValidateSnapshot(SnapshotCompanies? companies, SnapshotValidationContext context)
    {
        if (companies is null)
            throw new ArgumentException("Save snapshot is missing company state.");
        if (companies.Companies.IsDefault)
            throw new ArgumentException("Save snapshot is missing company state.");

        var content = context.Content;
        var definitions = content.Companies.ToDictionary(
            company => company.Id,
            StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var employed = 0;
        foreach (var company in companies.Companies)
        {
            if (company is null)
                throw new ArgumentException("Save snapshot contains a null company entry.");
            if (string.IsNullOrWhiteSpace(company.Id))
                throw new ArgumentException("Save snapshot company entries require an ID.");
            if (!definitions.TryGetValue(company.Id, out var definition))
                throw new ArgumentException($"Save snapshot references unknown company '{company.Id}'.");
            if (!seen.Add(company.Id))
                throw new ArgumentException($"Save snapshot contains duplicate company '{company.Id}'.");
            if (!double.IsFinite(company.Reputation) || company.Reputation < 0d)
            {
                throw new ArgumentException(
                    $"Saved reputation for company '{definition.Id}' must be finite and non-negative.");
            }
            if (company.IsEmployed)
            {
                employed++;
                if (string.IsNullOrWhiteSpace(company.RankId))
                    throw new ArgumentException($"Saved employment for company '{definition.Id}' requires a rank ID.");
                if (!definition.Ranks.Any(rank =>
                        string.Equals(rank.Id, company.RankId, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new ArgumentException(
                        $"Saved employment references unknown rank '{company.RankId}' for company '{definition.Id}'.");
                }
            }
            else if (!string.IsNullOrEmpty(company.RankId))
            {
                throw new ArgumentException(
                    $"Saved company '{definition.Id}' has a rank but is not employed.");
            }
        }

        if (seen.Count != definitions.Count)
            throw new ArgumentException("Save snapshot is missing state for one or more companies.");
        if (employed > 1)
            throw new ArgumentException("Save snapshot cannot employ the player at more than one company.");
    }

    public SnapshotCompanies Capture(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var entries = content.Companies
            .OrderBy(company => company.Id, StringComparer.OrdinalIgnoreCase)
            .Select(company =>
            {
                var employed = IsEmployedAt(company.Id);
                return new SnapshotCompany(
                    company.Id,
                    GetReputation(company.Id),
                    employed,
                    employed ? employedRankId ?? string.Empty : string.Empty);
            })
            .ToImmutableArray();
        return new SnapshotCompanies(entries);
    }

    public void Restore(SnapshotCompanies snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        reputation.Clear();
        employedCompanyId = null;
        employedRankId = null;
        foreach (var company in snapshot.Companies)
        {
            if (company.Reputation > 0d)
                reputation[company.Id] = company.Reputation;
            if (company.IsEmployed)
            {
                employedCompanyId = company.Id;
                employedRankId = company.RankId;
            }
        }
    }
}

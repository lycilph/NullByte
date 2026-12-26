using NullByte.Core.Content;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Companies;

public sealed record SnapshotCompany(
    string Id,
    double Reputation,
    bool IsEmployed,
    string CareerId,
    string RankId);

public sealed record SnapshotCompanies(ImmutableArray<SnapshotCompany> Companies);

internal sealed record CompanyJob(string CareerId, string RankId);

internal sealed class CompanyState : ICompanyStateView
{
    private readonly Dictionary<string, double> reputation = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CompanyJob> jobs = new(StringComparer.OrdinalIgnoreCase);

    public bool IsEmployedAt(string companyId) => jobs.ContainsKey(companyId);

    public string? GetEmployedCareerId(string companyId) =>
        jobs.TryGetValue(companyId, out var job) ? job.CareerId : null;

    public string? GetEmployedRankId(string companyId) =>
        jobs.TryGetValue(companyId, out var job) ? job.RankId : null;

    public CompanyJob? GetJob(string companyId) =>
        jobs.TryGetValue(companyId, out var job) ? job : null;

    public double GetReputation(string companyId) => reputation.GetValueOrDefault(companyId);

    public void SetJob(string companyId, string careerId, string rankId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(careerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(rankId);
        jobs[companyId] = new CompanyJob(careerId, rankId);
    }

    public void Promote(string companyId, string rankId)
    {
        if (!jobs.TryGetValue(companyId, out var current))
            throw new InvalidOperationException("Cannot promote an unemployed player.");
        ArgumentException.ThrowIfNullOrWhiteSpace(rankId);
        jobs[companyId] = current with { RankId = rankId };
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
                if (string.IsNullOrWhiteSpace(company.CareerId))
                    throw new ArgumentException($"Saved employment for company '{definition.Id}' requires a career ID.");
                var career = definition.FindCareer(company.CareerId);
                if (career is null)
                {
                    throw new ArgumentException(
                        $"Saved employment references unknown career '{company.CareerId}' for company '{definition.Id}'.");
                }
                if (string.IsNullOrWhiteSpace(company.RankId))
                    throw new ArgumentException($"Saved employment for company '{definition.Id}' requires a rank ID.");
                if (career.FindRank(company.RankId) is null)
                {
                    throw new ArgumentException(
                        $"Saved employment references unknown rank '{company.RankId}' for career '{career.Id}' of company '{definition.Id}'.");
                }
            }
            else if (!string.IsNullOrEmpty(company.CareerId) || !string.IsNullOrEmpty(company.RankId))
            {
                throw new ArgumentException(
                    $"Saved company '{definition.Id}' has a career or rank but is not employed.");
            }
        }

        if (seen.Count != definitions.Count)
            throw new ArgumentException("Save snapshot is missing state for one or more companies.");
    }

    public SnapshotCompanies Capture(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var entries = content.Companies
            .OrderBy(company => company.Id, StringComparer.OrdinalIgnoreCase)
            .Select(company =>
            {
                var employed = jobs.TryGetValue(company.Id, out var job);
                return new SnapshotCompany(
                    company.Id,
                    GetReputation(company.Id),
                    employed,
                    employed ? job!.CareerId : string.Empty,
                    employed ? job!.RankId : string.Empty);
            })
            .ToImmutableArray();
        return new SnapshotCompanies(entries);
    }

    public void Restore(SnapshotCompanies snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        reputation.Clear();
        jobs.Clear();
        foreach (var company in snapshot.Companies)
        {
            if (company.Reputation > 0d)
                reputation[company.Id] = company.Reputation;
            if (company.IsEmployed)
                jobs[company.Id] = new CompanyJob(company.CareerId, company.RankId);
        }
    }
}

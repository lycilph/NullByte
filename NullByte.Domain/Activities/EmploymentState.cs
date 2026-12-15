namespace NullByte.Domain.Activities;

public sealed class EmploymentState
{
    private readonly Dictionary<string, double> reputation = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string Career, int Rank)> jobs = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, double> Reputation => reputation;
    public IReadOnlyDictionary<string, (string Career, int Rank)> Jobs => jobs;

    public double GetReputation(string company) => reputation.GetValueOrDefault(company);

    public void AddReputation(string company, double amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(company);
        if (!double.IsFinite(amount) || amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        reputation[company] = GetReputation(company) + amount;
    }

    public (string Career, int Rank)? GetJob(string company) =>
        jobs.TryGetValue(company, out var value) ? value : null;

    public void SetJob(string company, string career, int rank)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(company);
        ArgumentException.ThrowIfNullOrWhiteSpace(career);
        ArgumentOutOfRangeException.ThrowIfNegative(rank);
        jobs[company] = (career, rank);
    }

    public void Restore(
        IEnumerable<KeyValuePair<string, double>> savedReputation,
        IEnumerable<KeyValuePair<string, (string Career, int Rank)>> savedJobs)
    {
        ArgumentNullException.ThrowIfNull(savedReputation);
        ArgumentNullException.ThrowIfNull(savedJobs);
        foreach (var item in savedReputation)
        {
            if (string.IsNullOrWhiteSpace(item.Key) || !double.IsFinite(item.Value) || item.Value < 0)
                throw new ArgumentException("Saved company reputation is invalid.", nameof(savedReputation));
            reputation.Add(item.Key, item.Value);
        }

        foreach (var item in savedJobs)
        {
            if (string.IsNullOrWhiteSpace(item.Key) || string.IsNullOrWhiteSpace(item.Value.Career) || item.Value.Rank < 0)
                throw new ArgumentException("Saved company employment is invalid.", nameof(savedJobs));
            jobs.Add(item.Key, item.Value);
        }
    }
}

namespace NullByte.ScriptApi;

/// <summary>
/// Working, studying, training and crime exposed through <c>nb.Activities</c>.
/// The player does one thing at a time; anything a script starts runs in the
/// background (with the reduced background rewards), so a script can never
/// take over the player's focused activity. Names are the catalogue ids the
/// terminal uses (<c>algorithms</c>, <c>pixelworks</c>, <c>shoplift</c>, …),
/// matched case-insensitively, display names included.
/// </summary>
public interface IScriptActivitiesApi
{
    /// <summary>Starts working for a company, at the highest rank the player qualifies for. The career can be left out if the player already has a job there.</summary>
    [RamCost(2.0)]
    Task<ScriptActivityActionResult> WorkAsync(string company, string career = "");

    /// <summary>Starts a university course. The university can be left out (the cheapest eligible facility is used).</summary>
    [RamCost(2.0)]
    Task<ScriptActivityActionResult> StudyAsync(string course, string university = "");

    /// <summary>Starts training a skill at a gym. The gym can be left out (the cheapest gym is used). <paramref name="skill"/> is a training course name such as <c>strength</c>.</summary>
    [RamCost(2.0)]
    Task<ScriptActivityActionResult> TrainAsync(string skill, string gym = "");

    /// <summary>
    /// Makes one attempt at a crime and waits for it to end. If the player is
    /// busy with something else, it does not start and the outcome says so.
    /// While the game clock is paused the attempt cannot resolve, so this
    /// waits until game time resumes or the script is cancelled.
    /// </summary>
    [RamCost(2.0)]
    Task<ScriptCrimeOutcome> CrimeAsync(string crime);

    /// <summary>Stops whatever the player is doing. Returns false if they were not doing anything.</summary>
    [RamCost(1.0)]
    Task<bool> StopAsync();

    /// <summary>Gets what the player is doing right now, or null if nothing.</summary>
    [RamCost(1.0)]
    Task<ScriptActivityStatus?> GetStatusAsync();

    /// <summary>Gets the level of a skill (<c>hacking</c>, <c>strength</c>, <c>defense</c>, <c>dexterity</c>, <c>agility</c> or <c>charisma</c>).</summary>
    [RamCost(0.1)]
    Task<int> GetSkillLevelAsync(string skill);

    /// <summary>Gets the chance that the player's next attempt at a crime succeeds.</summary>
    [RamCost(0.5)]
    Task<double> GetCrimeChanceAsync(string crime);

    /// <summary>Gets the reputation the player has earned with a company.</summary>
    [RamCost(0.5)]
    Task<double> GetReputationAsync(string company);

    /// <summary>Gets the job the player holds at a company, or null if none. Rank/Title are the rank the player would work at now (which may exceed the last worked rank).</summary>
    [RamCost(0.5)]
    Task<ScriptJobInfo?> GetJobAsync(string company);

    /// <summary>Lists the ids of the crimes.</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> GetCrimesAsync();

    /// <summary>Lists the ids of the courses (university courses and gym courses).</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> GetCoursesAsync();

    /// <summary>Lists the ids of the companies.</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> GetCompaniesAsync();
}

/// <summary>Outcome of asking for an activity to start from a script. Code is the stable rejection code when Succeeded is false.</summary>
public sealed record ScriptActivityActionResult(bool Succeeded, string Message, string Code = "");

/// <summary>How one attempt at a crime went, as seen by a script. Code is the stable rejection code when Started is false.</summary>
public sealed record ScriptCrimeOutcome(
    bool Started,
    bool Completed,
    bool Succeeded,
    double Chance,
    double Money,
    IReadOnlyDictionary<string, double> Experience,
    string Message,
    string Code = "");

/// <summary>What the player is doing right now, as seen by a script.</summary>
public sealed record ScriptActivityStatus(
    string Kind,
    string Description,
    bool InBackground,
    TimeSpan Elapsed,
    double NetMoney,
    double Experience,
    int Attempts,
    int Successes);

/// <summary>A job the player holds, as seen by a script.</summary>
public sealed record ScriptJobInfo(string Company, string Career, string Title, int Rank, int Ranks);

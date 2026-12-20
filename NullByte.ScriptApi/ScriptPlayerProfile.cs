namespace NullByte.ScriptApi;

public sealed record ScriptPlayerProfile(
    decimal Money,
    string HomeServer,
    string CurrentServer,
    string CurrentDirectory,
    int HackingLevel,
    double HackingExperience,
    IReadOnlyList<string> DiscoveredServers);

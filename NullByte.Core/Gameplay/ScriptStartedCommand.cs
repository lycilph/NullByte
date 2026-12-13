namespace NullByte.Core.Gameplay;

/// <summary>Reports that a script process has been created and is about to execute.</summary>
public sealed record ScriptStartedCommand(
    int ProcessId,
    string Hostname,
    string Filename,
    int Threads,
    double RamCost) : ICommand<bool>;

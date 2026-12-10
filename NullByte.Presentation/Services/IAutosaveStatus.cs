namespace NullByte.Presentation.Services;

/// <summary>
/// Read-only autosave status exposed to presentation consumers.
/// </summary>
public interface IAutosaveStatus
{
    event EventHandler? StatusChanged;

    DateTimeOffset? LastAutosaveAt { get; }

    string? LastError { get; }

    bool IsSaving { get; }
}

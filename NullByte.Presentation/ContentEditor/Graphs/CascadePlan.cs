namespace NullByte.Presentation.ContentEditor.Graphs;

/// <summary>
/// Describes a graph delete/disconnect operation before it is applied. Computing the
/// plan must not mutate documents; <see cref="Apply"/> performs the planned change.
/// </summary>
public sealed class CascadePlan
{
    public CascadePlan(
        string title,
        string primaryDescription,
        IReadOnlyList<string> additionalRemovals,
        Action apply)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(primaryDescription);
        ArgumentNullException.ThrowIfNull(additionalRemovals);
        ArgumentNullException.ThrowIfNull(apply);
        Title = title;
        PrimaryDescription = primaryDescription;
        AdditionalRemovals = additionalRemovals.ToArray();
        Apply = apply;
    }

    public string Title { get; }

    public string PrimaryDescription { get; }

    public IReadOnlyList<string> AdditionalRemovals { get; }

    public Action Apply { get; }

    public bool RequiresConfirmation => AdditionalRemovals.Count > 0;

    public string BuildMessage()
    {
        if (AdditionalRemovals.Count == 0)
            return PrimaryDescription;
        return PrimaryDescription +
            "\n\nThis also removes:\n" +
            string.Join('\n', AdditionalRemovals.Select(item => $"- {item}"));
    }
}

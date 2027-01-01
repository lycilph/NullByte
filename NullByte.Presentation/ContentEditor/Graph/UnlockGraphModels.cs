using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.Graph;

public enum UnlockGraphNodeKind
{
    Initial,
    Unlock,
    Rule,
    Milestone,
    Program,
    Hardware,
    JournalGuide,
    Condition,
    MissingReference
}

public enum UnlockGraphEdgeKind
{
    Grant,
    Initial,
    Requirement
}

public readonly record struct UnlockGraphPoint(double X, double Y);

public sealed record UnlockGraphTarget(
    string ContentTypeIdentifier,
    string DefinitionIdentity,
    string? JsonPath = null);

public sealed record UnlockGraphNode(
    string Id,
    UnlockGraphNodeKind Kind,
    string Label,
    string Detail,
    UnlockGraphTarget? Target,
    IReadOnlyList<ContentDiagnostic> Diagnostics,
    bool IsCycle,
    bool IsOrphan,
    bool IsUnreferencedSource,
    string? DefinitionId = null,
    string? JsonPath = null);

public sealed record UnlockGraphEdge(
    string Id,
    string SourceId,
    string TargetId,
    UnlockGraphEdgeKind Kind,
    string Label,
    UnlockGraphTarget? Target,
    IReadOnlyList<ContentDiagnostic> Diagnostics,
    bool IsCycle,
    bool IsInvalid);

public sealed record UnlockGraphProjection(
    IReadOnlyList<UnlockGraphNode> Nodes,
    IReadOnlyList<UnlockGraphEdge> Edges,
    IReadOnlyList<ContentDiagnostic> Diagnostics);

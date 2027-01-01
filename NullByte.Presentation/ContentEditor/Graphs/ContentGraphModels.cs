namespace NullByte.Presentation.ContentEditor.Graphs;

public readonly record struct ContentGraphPoint(double X, double Y);

public sealed record ContentGraphNode(
    string Id,
    string Label,
    string Detail,
    string KindLabel,
    string? ContentTypeId,
    string? DefinitionId,
    string? JsonPath,
    bool IsMissingReference = false,
    string Badge = "");

public sealed record ContentGraphEdge(
    string Id,
    string SourceId,
    string TargetId,
    string Label,
    string KindLabel,
    string? JsonPath,
    bool IsInvalid = false);

public sealed record ContentGraphProjection(
    IReadOnlyList<ContentGraphNode> Nodes,
    IReadOnlyList<ContentGraphEdge> Edges);

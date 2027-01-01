using NullByte.Presentation.ContentEditor.Documents;
using System.Globalization;

namespace NullByte.Presentation.ContentEditor.Graph;

/// <summary>
/// Projects the in-memory content documents into a deterministic unlock relationship graph.
/// Pure and WPF/Nodify-free so it can be unit-tested independently of the view.
/// </summary>
public static class UnlockGraphProjector
{
    private const string InitialNodeId = "initial:availability";

    public static UnlockGraphProjection Project(ContentPackWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);

        var builder = new Builder(workspace);
        return builder.Build();
    }

    private sealed class Builder
    {
        private readonly ContentPackWorkspace workspace;
        private readonly Dictionary<string, UnlockGraphNode> nodes = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<ContentDiagnostic>> nodeDiagnostics = new(StringComparer.Ordinal);
        private readonly List<UnlockGraphEdge> edges = [];
        private readonly List<ContentDiagnostic> diagnostics = [];
        private readonly HashSet<string> sourceCandidates = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> unlockIndices = new(StringComparer.Ordinal);
        private int edgeSequence;
        private string unlockSourceFile = "narrative-unlocks.json";
        private const string GraphDiagnosticCode = "content.unlock-graph";

        public Builder(ContentPackWorkspace workspace) => this.workspace = workspace;

        public UnlockGraphProjection Build()
        {
            var unlocks = workspace.FindDocumentBySection("narrative.unlocks");
            var unlocksRoot = unlocks?.Root as ContentJsonObject;
            var unlocksFile = unlocks?.RelativePath ?? "narrative-unlocks.json";
            unlockSourceFile = unlocksFile;

            ReadUnlocks(unlocksRoot, unlocksFile);
            ReadPrograms();
            ReadHardware();
            ReadRules();
            var journalGuides = workspace.FindDocumentBySection("narrative.journalGuideEntries");
            ReadJournalGuides(
                journalGuides?.Root as ContentJsonObject,
                journalGuides?.RelativePath ?? "narrative-journal-guide-entries.json");
            var dialogues = workspace.FindDocumentBySection("narrative.dialogues");
            ReadDialogueConditions(
                dialogues?.Root as ContentJsonObject,
                dialogues?.RelativePath ?? "narrative-dialogues.json");

            var nodeList = nodes.Values
                .OrderBy(node => node.Id, StringComparer.Ordinal)
                .Select(node =>
                {
                    var nodeDiagnosticsList = node.Diagnostics.ToList();
                    if (nodeDiagnostics.TryGetValue(node.Id, out var extra))
                        nodeDiagnosticsList.AddRange(extra);
                    return node with
                    {
                        Diagnostics = nodeDiagnosticsList
                            .Distinct()
                            .OrderBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)
                            .ThenBy(diagnostic => diagnostic.JsonPath, StringComparer.Ordinal)
                            .ThenBy(diagnostic => diagnostic.Message, StringComparer.Ordinal)
                            .ToArray()
                    };
                })
                .ToList();

            var edgeList = edges
                .OrderBy(edge => edge.Id, StringComparer.Ordinal)
                .ToArray();

            AnalyzeCyclesAndOrphans(nodeList, edgeList);
            nodeList = nodeList
                .Select(node =>
                {
                    var nodeDiagnosticsList = node.Diagnostics.ToList();
                    if (nodeDiagnostics.TryGetValue(node.Id, out var extra))
                        nodeDiagnosticsList.AddRange(extra);
                    return node with
                    {
                        Diagnostics = nodeDiagnosticsList
                            .Distinct()
                            .OrderBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)
                            .ThenBy(diagnostic => diagnostic.JsonPath, StringComparer.Ordinal)
                            .ThenBy(diagnostic => diagnostic.Message, StringComparer.Ordinal)
                            .ToArray()
                    };
                })
                .OrderBy(node => node.Id, StringComparer.Ordinal)
                .ToList();

            return new UnlockGraphProjection(
                nodeList,
                edges.OrderBy(edge => edge.Id, StringComparer.Ordinal).ToArray(),
                diagnostics
                    .Distinct()
                    .OrderBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)
                    .ThenBy(diagnostic => diagnostic.SourceFile, StringComparer.Ordinal)
                    .ThenBy(diagnostic => diagnostic.DefinitionId, StringComparer.Ordinal)
                    .ThenBy(diagnostic => diagnostic.JsonPath, StringComparer.Ordinal)
                    .ThenBy(diagnostic => diagnostic.Message, StringComparer.Ordinal)
                    .ToArray());
        }

        private void ReadUnlocks(ContentJsonObject? unlocksRoot, string unlocksFile)
        {
            if (unlocksRoot is null ||
                !ContentJsonPath.TryResolve(unlocksRoot, "/unlocks", out var unlockNode) ||
                unlockNode is not ContentJsonArray unlocks)
            {
                return;
            }

            for (var index = 0; index < unlocks.Items.Count; index++)
            {
                if (unlocks.Items[index].Value is not ContentJsonObject unlock)
                    continue;
                var id = ReadString(unlock, "id");
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                unlockIndices[id] = index;
                var name = ReadString(unlock, "name");
                var description = ReadString(unlock, "description");
                var path = $"/unlocks/{index}";
                var target = new UnlockGraphTarget("narrative.unlocks", id, path);
                var nodeId = UnlockNodeId(id);
                nodes[nodeId] = new UnlockGraphNode(
                    nodeId,
                    UnlockGraphNodeKind.Unlock,
                    string.IsNullOrWhiteSpace(name) ? id : name!,
                    string.IsNullOrWhiteSpace(description) ? id : description!,
                    target,
                    [],
                    false,
                    false,
                    false,
                    id,
                    path);

                if (ReadBoolean(unlock, "initiallyAvailable"))
                {
                    EnsureInitialNode();
                    AddEdge(
                        InitialNodeId,
                        nodeId,
                        UnlockGraphEdgeKind.Initial,
                        "initial",
                        new UnlockGraphTarget("narrative.unlocks", id, $"{path}/initiallyAvailable"),
                        unlocksFile,
                        id,
                        $"{path}/initiallyAvailable");
                }
            }
        }

        private void ReadPrograms()
        {
            var document = workspace.FindDocumentBySection("programs");
            var root = document?.Root as ContentJsonObject;
            var file = document?.RelativePath ?? "programs.json";
            if (root is null || !ContentJsonPath.TryResolve(root, "/programs", out var node) || node is not ContentJsonArray programs)
                return;
            for (var index = 0; index < programs.Items.Count; index++)
            {
                if (programs.Items[index].Value is not ContentJsonObject program)
                    continue;
                var id = ReadString(program, "id");
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                var name = ReadString(program, "name");
                var path = $"/programs/{index}";
                var nodeId = $"program:{id}";
                AddNode(new UnlockGraphNode(
                    nodeId,
                    UnlockGraphNodeKind.Program,
                    string.IsNullOrWhiteSpace(name) ? id! : name!,
                    $"Program · {id}",
                    new UnlockGraphTarget("programs.programs", id!, path),
                    [],
                    false,
                    false,
                    false,
                    id,
                    path));
                sourceCandidates.Add(nodeId);
                if (program.Get("effects") is ContentJsonArray effects)
                {
                    for (var effectIndex = 0; effectIndex < effects.Items.Count; effectIndex++)
                    {
                        if (effects.Items[effectIndex].Value is not ContentJsonObject effect ||
                            ReadString(effect, "kind") != "grantUnlock")
                        {
                            continue;
                        }
                        var unlockId = ReadString(effect, "unlockId");
                        if (string.IsNullOrWhiteSpace(unlockId))
                            continue;
                        var effectPath = $"{path}/effects/{effectIndex}/unlockId";
                        var targetId = EnsureUnlockReference(
                            unlockId,
                            file,
                            id!,
                            "programs.programs",
                            effectPath,
                            $"Program '{id}'");
                        AddEdge(
                            nodeId,
                            targetId,
                            UnlockGraphEdgeKind.Grant,
                            "grant",
                            new UnlockGraphTarget("programs.programs", id!, effectPath),
                            file,
                            id!,
                            effectPath);
                    }
                }
            }
        }

        private void ReadHardware()
        {
            var document = workspace.FindDocumentBySection("hardware");
            var root = document?.Root as ContentJsonObject;
            var file = document?.RelativePath ?? "hardware.json";
            if (root is null || !ContentJsonPath.TryResolve(root, "/hardware", out var node) || node is not ContentJsonArray hardware)
                return;
            for (var index = 0; index < hardware.Items.Count; index++)
            {
                if (hardware.Items[index].Value is not ContentJsonObject item)
                    continue;
                var id = ReadString(item, "id");
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                var name = ReadString(item, "name");
                var path = $"/hardware/{index}";
                var nodeId = $"hardware:{id}";
                AddNode(new UnlockGraphNode(
                    nodeId,
                    UnlockGraphNodeKind.Hardware,
                    string.IsNullOrWhiteSpace(name) ? id! : name!,
                    $"Hardware · {id}",
                    new UnlockGraphTarget("hardware.hardware", id!, path),
                    [],
                    false,
                    false,
                    false,
                    id,
                    path));
                sourceCandidates.Add(nodeId);
                if (item.Get("effects") is ContentJsonArray effects)
                {
                    for (var effectIndex = 0; effectIndex < effects.Items.Count; effectIndex++)
                    {
                        if (effects.Items[effectIndex].Value is not ContentJsonObject effect ||
                            ReadString(effect, "kind") != "grantGameplayUnlock")
                        {
                            continue;
                        }
                        var unlockId = ReadString(effect, "unlockId");
                        if (string.IsNullOrWhiteSpace(unlockId))
                            continue;
                        var effectPath = $"{path}/effects/{effectIndex}/unlockId";
                        var targetId = EnsureUnlockReference(
                            unlockId,
                            file,
                            id!,
                            "hardware.hardware",
                            effectPath,
                            $"Hardware '{id}'");
                        AddEdge(
                            nodeId,
                            targetId,
                            UnlockGraphEdgeKind.Grant,
                            "grant",
                            new UnlockGraphTarget("hardware.hardware", id!, effectPath),
                            file,
                            id!,
                            effectPath);
                    }
                }
            }
        }

        private void ReadRules()
        {
            var document = workspace.FindDocumentBySection("eventRules");
            var root = document?.Root as ContentJsonObject;
            var file = document?.RelativePath ?? "event-rules.json";
            if (root is null || !ContentJsonPath.TryResolve(root, "/rules", out var node) || node is not ContentJsonArray rules)
                return;

            var parsedRules = new List<(ContentJsonObject Rule, string Id, string Path, string NodeId)>();
            for (var index = 0; index < rules.Items.Count; index++)
            {
                if (rules.Items[index].Value is not ContentJsonObject rule)
                    continue;
                var id = ReadString(rule, "id");
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                var milestone = ReadBoolean(rule, "milestone");
                var path = $"/rules/{index}";
                var nodeId = $"rule:{id}";
                AddNode(new UnlockGraphNode(
                    nodeId,
                    milestone ? UnlockGraphNodeKind.Milestone : UnlockGraphNodeKind.Rule,
                    id!,
                    milestone ? "Milestone rule" : "Event rule",
                    new UnlockGraphTarget("eventRules.rules", id!, path),
                    [],
                    false,
                    false,
                    false,
                    id,
                    path));
                parsedRules.Add((rule, id!, path, nodeId));
            }

            foreach (var (rule, id, path, nodeId) in parsedRules)
            {
                var hasGrant = false;
                if (rule.Get("effects") is ContentJsonArray effects)
                {
                    for (var effectIndex = 0; effectIndex < effects.Items.Count; effectIndex++)
                    {
                        if (effects.Items[effectIndex].Value is not ContentJsonObject effect ||
                            ReadString(effect, "type") != "grantUnlock")
                        {
                            continue;
                        }
                        hasGrant = true;
                        var unlockId = ReadString(effect, "unlockId");
                        if (string.IsNullOrWhiteSpace(unlockId))
                            continue;
                        var effectPath = $"{path}/effects/{effectIndex}/unlockId";
                        var targetId = EnsureUnlockReference(
                            unlockId,
                            file,
                            id,
                            "eventRules.rules",
                            effectPath,
                            $"Rule '{id}'");
                        AddEdge(
                            nodeId,
                            targetId,
                            UnlockGraphEdgeKind.Grant,
                            "grant",
                            new UnlockGraphTarget("eventRules.rules", id, effectPath),
                            file,
                            id,
                            effectPath);
                    }
                }
                if (hasGrant)
                    sourceCandidates.Add(nodeId);

                if (rule.Get("requirements") is ContentJsonObject requirements)
                {
                    ReadConditionReferences(
                        requirements,
                        $"{path}/requirements",
                        id,
                        nodeId,
                        "eventRules.rules",
                        file,
                        requireConditionNode: false);
                }
            }
        }

        private void ReadJournalGuides(ContentJsonObject? guidesRoot, string guidesFile)
        {
            if (guidesRoot is null ||
                !ContentJsonPath.TryResolve(guidesRoot, "/journalGuideEntries", out var guideNode) ||
                guideNode is not ContentJsonArray guides)
            {
                return;
            }
            for (var index = 0; index < guides.Items.Count; index++)
            {
                if (guides.Items[index].Value is not ContentJsonObject guide)
                    continue;
                var id = ReadString(guide, "id");
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                var title = ReadString(guide, "title");
                var path = $"/journalGuideEntries/{index}";
                var nodeId = $"journal:{id}";
                AddNode(new UnlockGraphNode(
                    nodeId,
                    UnlockGraphNodeKind.JournalGuide,
                    string.IsNullOrWhiteSpace(title) ? id! : title!,
                    $"Journal guide · {id}",
                    new UnlockGraphTarget("narrative.journalGuideEntries", id!, path),
                    [],
                    false,
                    false,
                    false,
                    id,
                    path));
                if (guide.Get("requiredUnlockIds") is not ContentJsonArray required)
                    continue;
                for (var requiredIndex = 0; requiredIndex < required.Items.Count; requiredIndex++)
                {
                    if (required.Items[requiredIndex].Value is not ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar ||
                        string.IsNullOrWhiteSpace(scalar.StringValue))
                    {
                        continue;
                    }
                    var unlockId = scalar.StringValue!;
                    var propertyPath = $"{path}/requiredUnlockIds/{requiredIndex}";
                    var targetId = EnsureUnlockReference(
                        unlockId,
                        guidesFile,
                        id!,
                        "narrative.journalGuideEntries",
                        propertyPath,
                        $"Journal guide '{id}'");
                    AddEdge(
                        targetId,
                        nodeId,
                        UnlockGraphEdgeKind.Requirement,
                        "requires",
                        new UnlockGraphTarget("narrative.journalGuideEntries", id!, propertyPath),
                        guidesFile,
                        id!,
                        propertyPath);
                }
            }
        }

        private void ReadDialogueConditions(ContentJsonObject? dialoguesRoot, string dialoguesFile)
        {
            if (dialoguesRoot is null ||
                !ContentJsonPath.TryResolve(dialoguesRoot, "/dialogues", out var dialogueNode) ||
                dialogueNode is not ContentJsonArray dialogues)
            {
                return;
            }
            for (var dialogueIndex = 0; dialogueIndex < dialogues.Items.Count; dialogueIndex++)
            {
                if (dialogues.Items[dialogueIndex].Value is not ContentJsonObject dialogue)
                    continue;
                var dialogueId = ReadString(dialogue, "id");
                if (string.IsNullOrWhiteSpace(dialogueId))
                    continue;
                if (dialogue.Get("requirements") is ContentJsonObject requirements)
                {
                    ReadConditionReferences(
                        requirements,
                        $"/dialogues/{dialogueIndex}/requirements",
                        dialogueId,
                        dialogueId,
                        "narrative.dialogues",
                        dialoguesFile,
                        requireConditionNode: true);
                }
                if (dialogue.Get("nodes") is not ContentJsonArray nodes)
                    continue;
                for (var nodeIndex = 0; nodeIndex < nodes.Items.Count; nodeIndex++)
                {
                    if (nodes.Items[nodeIndex].Value is not ContentJsonObject node ||
                        node.Get("additions") is not ContentJsonArray additions)
                    {
                        continue;
                    }
                    for (var additionIndex = 0; additionIndex < additions.Items.Count; additionIndex++)
                    {
                        if (additions.Items[additionIndex].Value is not ContentJsonObject addition ||
                            addition.Get("condition") is not ContentJsonObject condition)
                        {
                            continue;
                        }
                        ReadConditionReferences(
                            condition,
                            $"/dialogues/{dialogueIndex}/nodes/{nodeIndex}/additions/{additionIndex}/condition",
                            dialogueId,
                            dialogueId,
                            "narrative.dialogues",
                            dialoguesFile,
                            requireConditionNode: true);
                    }
                }
            }
        }

        private void ReadConditionReferences(
            ContentJsonObject condition,
            string path,
            string ownerDefinitionId,
            string sourceDefinitionId,
            string sourceContentType,
            string sourceFile,
            bool requireConditionNode)
        {
            var capabilityRefs = new List<(string UnlockId, string Path)>();
            var milestoneRefs = new List<(string MilestoneId, string Path)>();
            CollectConditionReferences(condition, path, capabilityRefs, milestoneRefs);
            if (capabilityRefs.Count == 0 && milestoneRefs.Count == 0)
                return;

            var consumerId = requireConditionNode
                ? $"condition:{path}"
                : sourceDefinitionId;
            if (requireConditionNode)
            {
                var label = $"{ownerDefinitionId} · {DescribeConditionPath(path)}";
                AddNode(new UnlockGraphNode(
                    consumerId,
                    UnlockGraphNodeKind.Condition,
                    label,
                    "Dialogue condition",
                    new UnlockGraphTarget(sourceContentType, ownerDefinitionId, path),
                    [],
                    false,
                    false,
                    false,
                    ownerDefinitionId,
                    path));
            }

            foreach (var (unlockId, refPath) in capabilityRefs)
            {
                var targetId = EnsureUnlockReference(
                    unlockId,
                    sourceFile,
                    ownerDefinitionId,
                    sourceContentType,
                    refPath,
                    $"Condition in '{ownerDefinitionId}'");
                AddEdge(
                    targetId,
                    consumerId,
                    UnlockGraphEdgeKind.Requirement,
                    "requires",
                    new UnlockGraphTarget(sourceContentType, ownerDefinitionId, refPath),
                    sourceFile,
                    ownerDefinitionId,
                    refPath);
            }
            foreach (var (milestoneId, refPath) in milestoneRefs)
            {
                var targetId = EnsureMilestoneReference(
                    milestoneId,
                    sourceFile,
                    ownerDefinitionId,
                    sourceContentType,
                    refPath,
                    $"Condition in '{ownerDefinitionId}'");
                AddEdge(
                    targetId,
                    consumerId,
                    UnlockGraphEdgeKind.Requirement,
                    "requires",
                    new UnlockGraphTarget(sourceContentType, ownerDefinitionId, refPath),
                    sourceFile,
                    ownerDefinitionId,
                    refPath);
            }
        }

        private static void CollectConditionReferences(
            ContentJsonObject condition,
            string path,
            List<(string UnlockId, string Path)> unlockRefs,
            List<(string MilestoneId, string Path)> milestoneRefs)
        {
            var type = ReadString(condition, "type");
            switch (type)
            {
                case "capabilityAvailable":
                    var capability = ReadString(condition, "capabilityId");
                    if (!string.IsNullOrWhiteSpace(capability))
                        unlockRefs.Add((capability!, $"{path}/capabilityId"));
                    break;
                case "milestoneCompleted":
                    var milestone = ReadString(condition, "milestoneId");
                    if (!string.IsNullOrWhiteSpace(milestone))
                        milestoneRefs.Add((milestone!, $"{path}/milestoneId"));
                    break;
                case "allOf":
                case "anyOf":
                    if (condition.Get("conditions") is ContentJsonArray children)
                    {
                        for (var index = 0; index < children.Items.Count; index++)
                        {
                            if (children.Items[index].Value is ContentJsonObject child)
                            {
                                CollectConditionReferences(child, $"{path}/conditions/{index}", unlockRefs, milestoneRefs);
                            }
                        }
                    }
                    break;
                case "not":
                    if (condition.Get("condition") is ContentJsonObject inner)
                        CollectConditionReferences(inner, $"{path}/condition", unlockRefs, milestoneRefs);
                    break;
            }
        }

        private string EnsureUnlockReference(
            string unlockId,
            string sourceFile,
            string definitionId,
            string contentType,
            string jsonPath,
            string owner)
        {
            if (unlockIndices.TryGetValue(unlockId, out var index))
                return UnlockNodeId(unlockId);

            var missingId = $"missing:unlock:{unlockId}";
            var diagnostic = new ContentDiagnostic(
                ContentDiagnosticSeverity.Error,
                $"{GraphDiagnosticCode}.missing-unlock",
                $"{owner} references missing unlock '{unlockId}'.",
                SourceFile: sourceFile,
                ContentTypeId: contentType,
                DefinitionId: definitionId,
                JsonPath: jsonPath);
            diagnostics.Add(diagnostic);
            AddNode(new UnlockGraphNode(
                missingId,
                UnlockGraphNodeKind.MissingReference,
                $"Missing unlock: {unlockId}",
                $"No unlock definition with id '{unlockId}'",
                new UnlockGraphTarget(contentType, definitionId, jsonPath),
                [diagnostic],
                false,
                false,
                false,
                unlockId,
                jsonPath));
            return missingId;
        }

        private string EnsureMilestoneReference(
            string milestoneId,
            string sourceFile,
            string definitionId,
            string contentType,
            string jsonPath,
            string owner)
        {
            var ruleNode = nodes.TryGetValue($"rule:{milestoneId}", out var existing) &&
                existing.Kind == UnlockGraphNodeKind.Milestone
                    ? existing
                    : null;
            if (ruleNode is not null)
                return ruleNode.Id;

            var missingId = $"missing:milestone:{milestoneId}";
            var diagnostic = new ContentDiagnostic(
                ContentDiagnosticSeverity.Error,
                $"{GraphDiagnosticCode}.missing-milestone",
                $"{owner} references missing milestone rule '{milestoneId}'.",
                SourceFile: sourceFile,
                ContentTypeId: contentType,
                DefinitionId: definitionId,
                JsonPath: jsonPath);
            diagnostics.Add(diagnostic);
            AddNode(new UnlockGraphNode(
                missingId,
                UnlockGraphNodeKind.MissingReference,
                $"Missing milestone: {milestoneId}",
                $"No milestone rule with id '{milestoneId}'",
                new UnlockGraphTarget(contentType, definitionId, jsonPath),
                [diagnostic],
                false,
                false,
                false,
                milestoneId,
                jsonPath));
            return missingId;
        }

        private void EnsureInitialNode()
        {
            AddNode(new UnlockGraphNode(
                InitialNodeId,
                UnlockGraphNodeKind.Initial,
                "Initial availability",
                "Unlocks granted at run start",
                null,
                [],
                false,
                false,
                false,
                null,
                null));
            sourceCandidates.Add(InitialNodeId);
        }

        private void AddNode(UnlockGraphNode node)
        {
            if (!nodes.ContainsKey(node.Id))
                nodes[node.Id] = node;
        }

        private void AddEdge(
            string sourceId,
            string targetId,
            UnlockGraphEdgeKind kind,
            string label,
            UnlockGraphTarget? target,
            string sourceFile,
            string definitionId,
            string jsonPath)
        {
            var id = $"edge:{edgeSequence++}:{kind}:{sourceId}->{targetId}";
            ContentDiagnostic? diagnostic = null;
            foreach (var endpointId in new[] { targetId, sourceId })
            {
                if (nodes.TryGetValue(endpointId, out var endpoint) &&
                    endpoint.Kind == UnlockGraphNodeKind.MissingReference)
                {
                    diagnostic = endpoint.Diagnostics.FirstOrDefault(candidate =>
                            string.Equals(candidate.JsonPath, jsonPath, StringComparison.Ordinal)) ??
                        endpoint.Diagnostics.FirstOrDefault();
                    if (diagnostic is not null)
                        break;
                }
            }
            edges.Add(new UnlockGraphEdge(
                id,
                sourceId,
                targetId,
                kind,
                label,
                target,
                diagnostic is null ? [] : [diagnostic],
                false,
                diagnostic is not null));
        }

        private void AnalyzeCyclesAndOrphans(List<UnlockGraphNode> nodeList, IReadOnlyList<UnlockGraphEdge> edgeList)
        {
            var nodeIds = nodeList.Select(node => node.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            var adjacency = nodeIds.ToDictionary(
                id => id,
                _ => new List<string>(),
                StringComparer.Ordinal);
            foreach (var edge in edgeList.OrderBy(edge => edge.Id, StringComparer.Ordinal))
            {
                if (adjacency.ContainsKey(edge.SourceId) && adjacency.ContainsKey(edge.TargetId))
                    adjacency[edge.SourceId].Add(edge.TargetId);
            }

            var index = 0;
            var indices = new Dictionary<string, int>(StringComparer.Ordinal);
            var lowLinks = new Dictionary<string, int>(StringComparer.Ordinal);
            var stack = new Stack<string>();
            var onStack = new HashSet<string>(StringComparer.Ordinal);
            var components = new List<List<string>>();
            var nodeComponent = new Dictionary<string, int>(StringComparer.Ordinal);

            void Visit(string id)
            {
                indices[id] = index;
                lowLinks[id] = index;
                index++;
                stack.Push(id);
                onStack.Add(id);

                foreach (var target in adjacency[id])
                {
                    if (!indices.ContainsKey(target))
                    {
                        Visit(target);
                        lowLinks[id] = Math.Min(lowLinks[id], lowLinks[target]);
                    }
                    else if (onStack.Contains(target))
                    {
                        lowLinks[id] = Math.Min(lowLinks[id], indices[target]);
                    }
                }

                if (lowLinks[id] != indices[id])
                    return;

                var component = new List<string>();
                string current;
                do
                {
                    current = stack.Pop();
                    onStack.Remove(current);
                    component.Add(current);
                } while (!string.Equals(current, id, StringComparison.Ordinal));
                var componentIndex = components.Count;
                components.Add(component);
                foreach (var member in component)
                    nodeComponent[member] = componentIndex;
            }

            foreach (var id in nodeIds)
            {
                if (!indices.ContainsKey(id))
                    Visit(id);
            }

            var cyclicComponents = new HashSet<int>();
            for (var componentIndex = 0; componentIndex < components.Count; componentIndex++)
            {
                var component = components[componentIndex];
                if (component.Count > 1 ||
                    (component.Count == 1 && adjacency[component[0]].Contains(component[0], StringComparer.Ordinal)))
                {
                    cyclicComponents.Add(componentIndex);
                }
            }
            var cyclicIds = nodeComponent
                .Where(pair => cyclicComponents.Contains(pair.Value))
                .Select(pair => pair.Key)
                .ToHashSet(StringComparer.Ordinal);

            var incomingSourceCounts = nodeIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
            var outgoingCounts = nodeIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
            foreach (var edge in edgeList)
            {
                if (outgoingCounts.ContainsKey(edge.SourceId))
                    outgoingCounts[edge.SourceId]++;
                if (incomingSourceCounts.ContainsKey(edge.TargetId) &&
                    edge.Kind is UnlockGraphEdgeKind.Grant or UnlockGraphEdgeKind.Initial)
                {
                    incomingSourceCounts[edge.TargetId]++;
                }
            }

            for (var indexInList = 0; indexInList < nodeList.Count; indexInList++)
            {
                var node = nodeList[indexInList];
                var isOrphan = node.Kind == UnlockGraphNodeKind.Unlock &&
                    incomingSourceCounts.GetValueOrDefault(node.Id) == 0;
                var isUnreferencedSource = sourceCandidates.Contains(node.Id) &&
                    outgoingCounts.GetValueOrDefault(node.Id) == 0;
                var isCycle = cyclicIds.Contains(node.Id);
                var addedDiagnostics = new List<ContentDiagnostic>();
                if (isOrphan)
                {
                    addedDiagnostics.Add(new ContentDiagnostic(
                        ContentDiagnosticSeverity.Warning,
                        $"{GraphDiagnosticCode}.orphan-unlock",
                        $"Unlock '{node.DefinitionId ?? node.Id}' has no grant or initial-availability source.",
                        SourceFile: unlockSourceFile,
                        ContentTypeId: "narrative.unlocks",
                        DefinitionId: node.DefinitionId,
                        JsonPath: node.JsonPath));
                }
                if (isUnreferencedSource)
                {
                    addedDiagnostics.Add(new ContentDiagnostic(
                        ContentDiagnosticSeverity.Warning,
                        $"{GraphDiagnosticCode}.unreferenced-source",
                        $"Source '{node.Label}' does not reference or grant any unlock.",
                        DefinitionId: node.DefinitionId,
                        JsonPath: node.JsonPath));
                }
                if (isCycle)
                {
                    addedDiagnostics.Add(new ContentDiagnostic(
                        ContentDiagnosticSeverity.Warning,
                        $"{GraphDiagnosticCode}.cycle",
                        $"Graph node '{node.Label}' participates in a relationship cycle.",
                        DefinitionId: node.DefinitionId,
                        JsonPath: node.JsonPath));
                }
                if (addedDiagnostics.Count > 0)
                {
                    diagnostics.AddRange(addedDiagnostics);
                    nodeDiagnostics[node.Id] = addedDiagnostics;
                }
                nodeList[indexInList] = node with
                {
                    IsCycle = isCycle,
                    IsOrphan = isOrphan,
                    IsUnreferencedSource = isUnreferencedSource
                };
            }

            for (var indexInList = 0; indexInList < edges.Count; indexInList++)
            {
                var edge = edges[indexInList];
                if (nodeComponent.TryGetValue(edge.SourceId, out var sourceComponent) &&
                    nodeComponent.TryGetValue(edge.TargetId, out var targetComponent) &&
                    sourceComponent == targetComponent &&
                    cyclicComponents.Contains(sourceComponent))
                {
                    edges[indexInList] = edge with { IsCycle = true };
                }
            }
        }

        private static string UnlockNodeId(string id) => $"unlock:{id}";

        private static string DescribeConditionPath(string path)
        {
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length >= 1 && segments[^1] is "requirements" or "condition")
                return "condition";
            if (segments.Length >= 4 && segments[^2] == "additions")
                return $"addition {segments[^1]}";
            return "condition";
        }

        private static string? ReadString(ContentJsonObject obj, string name) =>
            obj.Get(name) switch
            {
                ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar => scalar.StringValue,
                _ => null
            };

        private static bool ReadBoolean(ContentJsonObject obj, string name) =>
            obj.Get(name) is ContentJsonScalar { Kind: ContentJsonNodeKind.Boolean } scalar &&
            scalar.BooleanValue;
    }
}

using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Text;
using NullByte.Core.Scripting;
using NullByte.Scripting.Compilation;

namespace NullByte.Scripting.LanguageService;

/// <summary>
/// Roslyn-backed completion for player scripts. The request supplies the
/// unsaved primary buffer and an immutable include snapshot; this service
/// never accesses the game runtime or virtual file system.
/// </summary>
public sealed partial class ScriptLanguageService : IScriptLanguageService, IDisposable
{
    private const string ScriptDocumentName = "NullByte.Script.g.cs";

    private static readonly Assembly[] HostAssemblies = MefHostServices.DefaultAssemblies
        .Append(typeof(CompletionService).Assembly)
        .Append(Assembly.Load("Microsoft.CodeAnalysis.CSharp.Features"))
        .Distinct()
        .ToArray();

    private readonly Lazy<WorkspaceState> workspaceState = new(
        CreateWorkspace,
        LazyThreadSafetyMode.ExecutionAndPublication);
    private int disposed;

    public ScriptLanguageService()
    {
    }

    private static WorkspaceState CreateWorkspace()
    {
        var workspace = new AdhocWorkspace(MefHostServices.Create(HostAssemblies));
        var projectId = ProjectId.CreateNewId();
        var scriptDocumentId = DocumentId.CreateNewId(projectId, ScriptDocumentName);

        var emptyText = SourceText.From(string.Empty, Encoding.UTF8);
        var project = ProjectInfo.Create(
                projectId,
                VersionStamp.Create(),
                "NullByte.Script",
                "NullByte.Script",
                LanguageNames.CSharp,
                compilationOptions: ScriptCompilationEnvironment.CompilationOptions,
                parseOptions: ScriptCompilationEnvironment.ParseOptions,
                metadataReferences: ScriptCompilationEnvironment.MetadataReferences)
            .WithDocuments([
                DocumentInfo.Create(
                    scriptDocumentId,
                    ScriptDocumentName,
                    loader: TextLoader.From(TextAndVersion.Create(emptyText, VersionStamp.Create())),
                    filePath: ScriptDocumentName)
            ]);

        workspace.AddProject(project);
        return new WorkspaceState(workspace, projectId, scriptDocumentId);
    }

    /// <summary>Initializes Roslyn completion services ahead of the first interactive request.</summary>
    public Task WarmUpAsync(CancellationToken cancellationToken = default) =>
        Task.Run(
            async () =>
            {
                await GetCompletionsAsync(
                    new ScriptLanguageRequest("warmup-completion", "warmup.cs", "nb.", 3, 0, []),
                    cancellationToken).ConfigureAwait(false);
                await GetHoverAsync(
                    new ScriptLanguageRequest(
                        "warmup-hover", "warmup.cs", "nb.Player.GetSkillsAsync", 22, 0, []),
                    cancellationToken).ConfigureAwait(false);
                await GetSignatureHelpAsync(
                    new ScriptLanguageRequest("warmup-signature", "warmup.cs", "nb.Server.HackAsync(", 19, 0, []),
                    cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);

    public async Task<ScriptCompletionResult> GetCompletionsAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.DocumentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.FileName);
        ArgumentNullException.ThrowIfNull(request.SourceText);
        ArgumentNullException.ThrowIfNull(request.IncludedFiles);

        cancellationToken.ThrowIfCancellationRequested();
        var offset = Math.Clamp(request.CaretOffset, 0, request.SourceText.Length);
        var prepared = await PrepareAsync(request, offset, cancellationToken).ConfigureAwait(false);

        var completionService = CompletionService.GetService(prepared.Document);
        if (completionService is null)
            throw new InvalidOperationException("Roslyn completion is unavailable. Check the Microsoft.CodeAnalysis.CSharp.Features dependency.");

        var trigger = request.TriggerKind == ScriptCompletionTriggerKind.Insertion
            && request.TriggerCharacter is { } triggerCharacter
                ? CompletionTrigger.CreateInsertionTrigger(triggerCharacter)
                : CompletionTrigger.Invoke;

        var list = await completionService.GetCompletionsAsync(
            prepared.Document,
            prepared.GeneratedPosition,
            trigger,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (list is null)
            return new ScriptCompletionResult(request.DocumentId, request.DocumentVersion, offset, []);

        var results = new List<ScriptCompletionItem>(list.ItemsList.Count);
        foreach (var item in list.ItemsList)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var change = await completionService.GetChangeAsync(
                prepared.Document,
                item,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            if (!prepared.GeneratedSource.TryMapGeneratedSpan(item.Span, out var primarySpan))
                continue;

            var changes = new List<ScriptTextChange>();
            var canMapAllChanges = true;
            foreach (var textChange in change.TextChanges)
            {
                if (!prepared.GeneratedSource.TryMapGeneratedSpan(textChange.Span, out var mappedSpan))
                {
                    canMapAllChanges = false;
                    break;
                }

                changes.Add(new ScriptTextChange(
                    mappedSpan.Start,
                    mappedSpan.Length,
                    textChange.NewText ?? string.Empty));
            }

            if (!canMapAllChanges)
                continue;

            var primaryIndex = changes.FindIndex(textChange =>
                textChange.Start == primarySpan.Start && textChange.Length == primarySpan.Length);
            if (primaryIndex < 0)
                continue;

            var primaryChange = changes[primaryIndex];
            changes.RemoveAt(primaryIndex);
            changes.Insert(0, primaryChange);

            var newCaretOffset = change.NewPosition is { } generatedCaret
                && prepared.GeneratedSource.TryMapGeneratedPosition(generatedCaret, out var mappedCaret)
                    ? mappedCaret
                    : primarySpan.Start + primaryChange.NewText.Length;

            results.Add(new ScriptCompletionItem(
                item.DisplayText + item.DisplayTextSuffix,
                item.Tags.FirstOrDefault() ?? "Text",
                item.SortText,
                changes,
                newCaretOffset,
                change.IncludesCommitCharacter));
        }

        return new ScriptCompletionResult(
            request.DocumentId,
            request.DocumentVersion,
            offset,
            results);
    }

    private async Task<PreparedDocument> PrepareAsync(
        ScriptLanguageRequest request,
        int offset,
        CancellationToken cancellationToken)
    {
        if (!ScriptPath.TryNormalizeFile(request.FileName, out var fileName, out var pathError))
            throw new ArgumentException($"Invalid script path '{request.FileName}': {pathError}", nameof(request));

        var includeSources = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in request.IncludedFiles)
        {
            if (ScriptPath.TryNormalizeFile(file.Path, out var includePath, out _))
                includeSources[includePath] = file.SourceText;
        }

        var resolver = new ScriptIncludeResolver(path =>
            Task.FromResult(includeSources.TryGetValue(path, out var source) ? source : null));

        var graph = await resolver.ResolveAsync(
            fileName,
            request.SourceText,
            cancellationToken).ConfigureAwait(false);

        var rootText = SourceText.From(
            ScriptIncludeScanner.Blank(request.SourceText, graph.Root.Directives),
            Encoding.UTF8);
        var rootTree = CSharpSyntaxTree.ParseText(
            rootText,
            ScriptCompilationEnvironment.ParseOptions,
            fileName,
            cancellationToken: cancellationToken);
        var generatedSource = ScriptSourceGenerator.GenerateMapped(
            rootText,
            rootTree.GetCompilationUnitRoot(cancellationToken),
            fileName);

        var state = workspaceState.Value;
        var solution = state.Workspace.CurrentSolution.WithDocumentText(
            state.ScriptDocumentId,
            SourceText.From(generatedSource.Text, Encoding.UTF8));

        foreach (var include in graph.Includes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var includeText = SourceText.From(
                ScriptIncludeScanner.Blank(include.Source, include.Directives),
                Encoding.UTF8);
            var documentId = DocumentId.CreateNewId(state.ProjectId, include.Path);
            solution = solution.AddDocument(
                documentId,
                include.Path,
                includeText,
                filePath: include.Path);
        }

        var document = solution.GetDocument(state.ScriptDocumentId)
            ?? throw new InvalidOperationException("The Roslyn script document could not be created.");

        return new PreparedDocument(
            document,
            generatedSource,
            generatedSource.ToGenerated(offset),
            graph.Diagnostics);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0 && workspaceState.IsValueCreated)
            workspaceState.Value.Workspace.Dispose();
    }

    private sealed record WorkspaceState(
        AdhocWorkspace Workspace,
        ProjectId ProjectId,
        DocumentId ScriptDocumentId);

    private sealed record PreparedDocument(
        Document Document,
        ScriptSourceGenerator.GeneratedScript GeneratedSource,
        int GeneratedPosition,
        IReadOnlyList<ScriptDiagnostic> IncludeDiagnostics);
}

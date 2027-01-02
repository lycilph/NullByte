using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Content;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.EventRules;
using NullByte.Presentation.ContentEditor.Graph;
using NullByte.Presentation.ContentEditor.Graphs;
using NullByte.Presentation.ContentEditor.Schema;
using NullByte.Presentation.ContentEditor.Tables;
using NullByte.Presentation.Shared.Dialogs;
using System.Collections.ObjectModel;
using System.Globalization;

namespace NullByte.Presentation.ContentEditor.Framework;

/// <summary>
/// Shared WPF-free editor workspace: content navigation, overview lists, common
/// definition editing, create/duplicate/delete operations, diagnostics and dirty state.
/// </summary>
public sealed partial class ContentEditorWorkspaceViewModel : ObservableObject
{
    private readonly ContentTypeRegistration[] registrations;
    private readonly IDialogService? dialogs;
    private readonly Dictionary<string, ContentJsonEditorViewModel> jsonEditors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (ContentJsonObject File, ContentJsonObject Discovery)> autoCreatedDiscoveryFiles =
        new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateDefinitionCommand))]
    public partial ContentTypeNavigationItem? SelectedContentType { get; set; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DuplicateDefinitionCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteDefinitionCommand))]
    public partial ContentOverviewItem? SelectedDefinition { get; set; }

    public ObservableCollection<ContentOverviewItem> OverviewItems { get; } = [];

    [ObservableProperty]
    public partial ContentDefinitionEditorViewModel? DefinitionEditor { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSpecializedEditor))]
    public partial EventRuleEditorViewModel? EventRuleEditor { get; set; }

    public bool HasSpecializedEditor => EventRuleEditor is not null;

    [ObservableProperty]
    public partial IReadOnlyList<ContentDiagnostic> Diagnostics { get; set; } = [];

    [ObservableProperty]
    public partial ContentDiagnostic? SelectedDiagnostic { get; set; }

    [ObservableProperty]
    public partial string? SelectedPropertyPath { get; set; }

    [ObservableProperty]
    public partial bool IsUnlockGraphVisible { get; set; }

    [ObservableProperty]
    public partial UnlockGraphViewModel UnlockGraph { get; set; } = null!;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsJsonMode))]
    [NotifyPropertyChangedFor(nameof(IsStructuredMode))]
    [NotifyCanExecuteChangedFor(nameof(ShowStructuredEditorCommand))]
    public partial ContentEditorMode Mode { get; set; } = ContentEditorMode.Structured;

    [ObservableProperty]
    public partial bool IsDefinitionPanelCollapsed { get; set; }

    [ObservableProperty]
    public partial bool IsDiagnosticsPanelCollapsed { get; set; }

    public string DiagnosticsPanelToggleLabel => IsDiagnosticsPanelCollapsed ? "Expand" : "Collapse";

    partial void OnIsDiagnosticsPanelCollapsedChanged(bool value) =>
        OnPropertyChanged(nameof(DiagnosticsPanelToggleLabel));

    [RelayCommand]
    private void ToggleDefinitionPanel() => IsDefinitionPanelCollapsed = !IsDefinitionPanelCollapsed;

    [RelayCommand]
    private void ToggleDiagnosticsPanel() => IsDiagnosticsPanelCollapsed = !IsDiagnosticsPanelCollapsed;

    [ObservableProperty]
    public partial ContentJsonEditorViewModel? JsonEditor { get; set; }

    [ObservableProperty]
    public partial BalanceTableViewModel? BalanceTable { get; set; }

    [ObservableProperty]
    public partial ContentGraphEditorViewModel? ActiveGraph { get; set; }

    public bool IsJsonMode => Mode == ContentEditorMode.Json;

    public bool IsStructuredMode => Mode == ContentEditorMode.Structured;

    public ContentViewArchetype CurrentViewArchetype =>
        SelectedContentType?.Registration.ViewArchetype ?? ContentViewArchetype.ListForm;

    public bool IsListFormView => CurrentViewArchetype == ContentViewArchetype.ListForm;

    public bool IsBalanceView => CurrentViewArchetype == ContentViewArchetype.Table;

    public bool IsGraphView => CurrentViewArchetype == ContentViewArchetype.Graph;

    public bool IsDialogueGraphView => ActiveGraph is DialogueGraphEditorViewModel;

    public bool IsDialogueTreeView =>
        ActiveGraph is DialogueGraphEditorViewModel { IsTreeLevel: true };

    partial void OnActiveGraphChanged(ContentGraphEditorViewModel? value)
    {
        OnPropertyChanged(nameof(IsDialogueGraphView));
        OnPropertyChanged(nameof(IsDialogueTreeView));
    }

    public ContentEditorWorkspaceViewModel(
        ContentPackWorkspace workspace,
        IEnumerable<ContentTypeRegistration> registrations,
        IDialogService? dialogs = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(registrations);

        Workspace = workspace;
        this.dialogs = dialogs;
        this.registrations = registrations.ToArray();
        var duplicate = this.registrations
            .GroupBy(registration => registration.Identifier, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
            throw new ArgumentException($"Duplicate content type identifier '{duplicate.Key}'.", nameof(registrations));

        ContentTypes = this.registrations.Select(registration => new ContentTypeNavigationItem(registration)).ToArray();
        Diagnostics = workspace.Diagnostics;
        UnlockGraph = new UnlockGraphViewModel(workspace, NavigateToUnlockGraphTarget);
        UnlockGraph.Refresh(Diagnostics);
        RefreshNavigationCounts();
        if (ContentTypes.Count > 0)
            SelectedContentType = ContentTypes[0];
    }

    public ContentPackWorkspace Workspace { get; }

    public IReadOnlyList<ContentTypeNavigationItem> ContentTypes { get; }

    public bool HasUnsavedChanges => Workspace.HasUnsavedChanges;

    public int DirtyDocumentCount => Workspace.DirtyDocumentCount;

    public IReadOnlyList<string> DirtyDocumentPaths => Workspace.DirtyDocumentPaths;

    public bool HasErrors => Diagnostics.Any(diagnostic => diagnostic.Severity == ContentDiagnosticSeverity.Error);

    public bool HasWarnings => Diagnostics.Any(diagnostic => diagnostic.Severity == ContentDiagnosticSeverity.Warning);

    public int ErrorCount => Diagnostics.Count(diagnostic => diagnostic.Severity == ContentDiagnosticSeverity.Error);

    public int WarningCount => Diagnostics.Count(diagnostic => diagnostic.Severity == ContentDiagnosticSeverity.Warning);

    public string ValidationSummary => ErrorCount == 0 && WarningCount == 0
        ? "No validation issues"
        : $"{ErrorCount} error{(ErrorCount == 1 ? string.Empty : "s")}, {WarningCount} warning{(WarningCount == 1 ? string.Empty : "s")}";

    [RelayCommand]
    private void Validate()
    {
        Workspace.Validate();
        UpdateDiagnostics();
    }

    [RelayCommand]
    private void ShowUnlockGraph()
    {
        Mode = ContentEditorMode.Structured;
        SelectedContentType = null;
        IsUnlockGraphVisible = true;
        UnlockGraph.Refresh(Diagnostics);
    }

    [RelayCommand]
    private void ShowJsonEditor()
    {
        if (IsUnlockGraphVisible)
            return;
        Mode = ContentEditorMode.Json;
        EnsureJsonEditorForSelectedContentType(reloadValidEditor: true);
        UpdateDiagnostics();
    }

    private bool CanShowStructuredEditor() =>
        Mode != ContentEditorMode.Json || JsonEditor?.IsValid != false;

    [RelayCommand(CanExecute = nameof(CanShowStructuredEditor))]
    private void ShowStructuredEditor()
    {
        if (!CanShowStructuredEditor())
            return;
        Mode = ContentEditorMode.Structured;
        EnsureArchetypeView();
        UpdateDiagnostics();
    }

    [RelayCommand(CanExecute = nameof(CanCreateDefinition))]
    private void CreateDefinition()
    {
        if (SelectedContentType?.Registration is not { } registration ||
            !TryGetCollection(registration, out _, out var array))
        {
            return;
        }

        var identity = ContentNodeFactory.NextUniqueId(array, registration, "new");
        ContentJsonObject node;
        if (registration.SpecializedEditor == ContentSpecializedEditor.EventRule)
        {
            node = new ContentJsonObject();
            node.Add(registration.IdentityProperty!, ContentJsonScalar.FromString(identity));
            var trigger = new ContentJsonObject();
            var events = new ContentJsonArray();
            var eventObject = new ContentJsonObject();
            eventObject.Add("event", ContentJsonScalar.FromString(EventCatalogue.Events[0].Id));
            events.Add(eventObject);
            trigger.Add("events", events);
            node.Add("trigger", trigger);
            node.Add("lifetime", ContentJsonScalar.FromString("run"));
            node.Add("effects", new ContentJsonArray());
        }
        else
        {
            var definitionSchema = ContentJsonSchemaCatalog.GetDefinitionSchema(
                registration.ManifestSection,
                registration.JsonPath);
            node = ContentNodeFactory.CreateDefinitionNode(registration, identity, definitionSchema);
        }

        array.Add(node);
        AfterStructuralChange(array.Items.Count - 1, identity);
    }

    [RelayCommand(CanExecute = nameof(CanDuplicateDefinition))]
    private void DuplicateDefinition()
    {
        if (SelectedContentType?.Registration is not { } registration ||
            SelectedDefinition is not { Node: ContentJsonObject source, Index: >= 0 } selected ||
            !TryGetCollection(registration, out _, out var array) ||
            selected.Index >= array.Items.Count)
        {
            return;
        }

        var existingIdentity = ReadString(source, registration.IdentityProperty) ?? string.Empty;
        var identity = ContentNodeFactory.NextUniqueId(
            array,
            registration,
            existingIdentity.Length == 0 ? "copy" : $"{existingIdentity}-copy");
        var clone = source.Clone();
        clone.Set(registration.IdentityProperty!, ContentJsonScalar.FromString(identity));
        var insertIndex = selected.Index + 1;
        array.Insert(insertIndex, clone);
        AfterStructuralChange(insertIndex, identity);
    }

    [RelayCommand(CanExecute = nameof(CanDeleteDefinition))]
    private void DeleteDefinition()
    {
        if (SelectedContentType?.Registration is not { } registration ||
            SelectedDefinition is not { Index: >= 0 } selected ||
            !TryGetCollection(registration, out _, out var array) ||
            selected.Index >= array.Items.Count)
        {
            return;
        }

        array.RemoveAt(selected.Index);
        if (array.Items.Count == 0)
        {
            AfterStructuralChange(null, null);
            return;
        }

        var nextIndex = Math.Min(selected.Index, array.Items.Count - 1);
        var nextNode = array.Items[nextIndex].Value;
        var nextIdentity = nextNode is ContentJsonObject nextObject
            ? ReadString(nextObject, registration.IdentityProperty)
            : null;
        AfterStructuralChange(nextIndex, nextIdentity);
    }

    public void MarkAllSaved()
    {
        Workspace.MarkAllSaved();
        NotifyStateChanged();
    }

    partial void OnSelectedContentTypeChanged(ContentTypeNavigationItem? value)
    {
        if (value is not null)
            IsUnlockGraphVisible = false;
        SelectedPropertyPath = null;
        RebuildOverview(preserveSelection: false);
        EnsureArchetypeView();
        NotifyArchetypeChanged();
        if (IsJsonMode)
        {
            EnsureJsonEditorForSelectedContentType(reloadValidEditor: true);
            UpdateDiagnostics();
        }
    }

    private void EnsureArchetypeView()
    {
        if (CurrentViewArchetype == ContentViewArchetype.Table)
        {
            ActiveGraph = null;
            if (BalanceTable is null)
                BalanceTable = new BalanceTableViewModel(Workspace, OnBalanceEdited);
            else
                BalanceTable.Refresh();
        }
        else if (CurrentViewArchetype == ContentViewArchetype.Graph)
        {
            EnsureGraphEditor();
        }
        else
        {
            ActiveGraph = null;
        }
    }

    private void EnsureGraphEditor()
    {
        if (SelectedContentType?.Registration is not { } registration)
        {
            ActiveGraph = null;
            return;
        }

        if (string.Equals(registration.Identifier, "network.servers", StringComparison.Ordinal))
        {
            ServerGraph ??= new ServerGraphEditorViewModel(Workspace, registration, OnGraphEdited, dialogs);
            ActiveGraph = ServerGraph;
            ServerGraph.Refresh(Diagnostics);
        }
        else if (string.Equals(registration.Identifier, "augmentations.augmentations", StringComparison.Ordinal))
        {
            AugmentationGraph ??= new AugmentationGraphEditorViewModel(Workspace, registration, OnGraphEdited, dialogs);
            ActiveGraph = AugmentationGraph;
            AugmentationGraph.Refresh(Diagnostics);
        }
        else if (string.Equals(registration.Identifier, "narrative.dialogues", StringComparison.Ordinal))
        {
            if (DialogueGraph is null)
            {
                DialogueGraph = new DialogueGraphEditorViewModel(Workspace, registration, OnGraphEdited, dialogs);
                DialogueGraph.PropertyChanged += OnDialogueGraphPropertyChanged;
            }
            ActiveGraph = DialogueGraph;
            DialogueGraph.Refresh(Diagnostics);
        }
    }

    [ObservableProperty]
    public partial ServerGraphEditorViewModel? ServerGraph { get; set; }

    [ObservableProperty]
    public partial AugmentationGraphEditorViewModel? AugmentationGraph { get; set; }

    [ObservableProperty]
    public partial DialogueGraphEditorViewModel? DialogueGraph { get; set; }

    private void OnDialogueGraphPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DialogueGraphEditorViewModel.IsTreeLevel) or
            nameof(DialogueGraphEditorViewModel.IsEntryLevel) or
            nameof(DialogueGraphEditorViewModel.Level))
        {
            OnPropertyChanged(nameof(IsDialogueTreeView));
        }
    }

    private void OnGraphEdited()
    {
        Workspace.Validate();
        RefreshNavigationCounts();
        ReloadJsonEditorIfClean();
        UpdateDiagnostics();
        NotifyStateChanged();
    }

    private void OnBalanceEdited()
    {
        Workspace.Validate();
        RefreshNavigationCounts();
        ReloadJsonEditorIfClean();
        UpdateDiagnostics();
        NotifyStateChanged();
    }

    private void NotifyArchetypeChanged()
    {
        OnPropertyChanged(nameof(CurrentViewArchetype));
        OnPropertyChanged(nameof(IsListFormView));
        OnPropertyChanged(nameof(IsBalanceView));
        OnPropertyChanged(nameof(IsGraphView));
        OnPropertyChanged(nameof(IsDialogueGraphView));
        OnPropertyChanged(nameof(IsDialogueTreeView));
    }

    partial void OnSearchTextChanged(string value)
    {
        RebuildOverview(preserveSelection: true);
    }

    partial void OnSelectedDiagnosticChanged(ContentDiagnostic? value)
    {
        if (value is not null)
            NavigateToDiagnostic(value);
    }

    partial void OnSelectedDefinitionChanged(ContentOverviewItem? value)
    {
        if (value is null)
        {
            DefinitionEditor = null;
            EventRuleEditor = null;
            return;
        }

        if (SelectedContentType?.Registration.SpecializedEditor == ContentSpecializedEditor.EventRule &&
            value.Node is ContentJsonObject ruleObject)
        {
            if (EventRuleEditor is not null && ReferenceEquals(EventRuleEditor.RuleNode, ruleObject))
                return;
            SelectedPropertyPath = null;
            DefinitionEditor = null;
            EventRuleEditor = new EventRuleEditorViewModel(
                ruleObject,
                GetReferenceChoices,
                OnDefinitionEdited,
                () => CanMoveSelectedRule(-1),
                () => MoveSelectedRule(-1),
                () => CanMoveSelectedRule(1),
                () => MoveSelectedRule(1));
            return;
        }

        EventRuleEditor = null;
        if (DefinitionEditor is not null && ReferenceEquals(DefinitionEditor.Node, value.Node))
            return;
        SelectedPropertyPath = null;
        var definitionSchema = SelectedContentType?.Registration is { } registration
            ? ContentJsonSchemaCatalog.GetDefinitionSchema(registration.ManifestSection, registration.JsonPath)
            : null;
        DefinitionEditor = new ContentDefinitionEditorViewModel(value.Node, OnDefinitionEdited, definitionSchema);
    }

    private void OnDefinitionEdited()
    {
        EnsureDiscoveryFilesForSelectedContentType();
        Workspace.Validate();
        RefreshNavigationCounts();
        RebuildOverview(preserveSelection: true);
        ReloadJsonEditorIfClean();
        UpdateDiagnostics();
        NotifyStateChanged();
    }

    private void AfterStructuralChange(int? preferredIndex, string? preferredIdentity)
    {
        EnsureDiscoveryFilesForSelectedContentType();
        Workspace.Validate();
        RefreshNavigationCounts();
        RebuildOverview(preferredIndex, preferredIdentity, preserveSelection: false);
        ReloadJsonEditorIfClean();
        UpdateDiagnostics();
        NotifyStateChanged();
    }

    private void OnJsonEditorChanged()
    {
        if (JsonEditor?.IsValid == true)
        {
            EnsureDiscoveryFilesForSelectedContentType();
            Workspace.Validate();
            RefreshNavigationCounts();
            RebuildOverview(preserveSelection: true);
            BalanceTable?.Refresh();
        }
        UpdateDiagnostics();
        NotifyStateChanged();
    }

    private void EnsureDiscoveryFilesForSelectedContentType()
    {
        if (SelectedContentType?.Registration is not { ManifestSection: "narrative.discoveries" })
            return;

        var discoveriesDocument = Workspace.FindDocumentBySection("narrative.discoveries");
        if (discoveriesDocument?.Root is not ContentJsonObject discoveriesRoot ||
            !ContentJsonPath.TryResolve(discoveriesRoot, "/discoveries", out var discoveriesNode) ||
            discoveriesNode is not ContentJsonArray discoveries)
        {
            return;
        }

        var filesDocument = Workspace.FindDocumentBySection("network.files");
        if (filesDocument?.Root is not ContentJsonObject filesRoot ||
            !ContentJsonPath.TryResolve(filesRoot, "/files", out var filesNode) ||
            filesNode is not ContentJsonArray files)
        {
            return;
        }

        var serversDocument = Workspace.FindDocumentBySection("network.servers");
        if (serversDocument?.Root is not ContentJsonObject serversRoot ||
            !ContentJsonPath.TryResolve(serversRoot, "/servers", out var serversNode) ||
            serversNode is not ContentJsonArray servers)
        {
            return;
        }

        Dictionary<string, string>? serverIdsByHostname = null;
        foreach (var discoveryItem in discoveries.Items)
        {
            if (discoveryItem.Value is not ContentJsonObject discovery)
                continue;
            var hostname = ReadString(discovery, "hostname")?.Trim();
            var path = ReadString(discovery, "path")?.Trim().Trim('/');
            if (string.IsNullOrEmpty(hostname) || string.IsNullOrEmpty(path))
                continue;

            serverIdsByHostname ??= ReadServerIdsByHostname(servers);
            if (!serverIdsByHostname.TryGetValue(hostname, out var serverId))
                continue;

            var content = ReadString(discovery, "textTemplate") ?? string.Empty;
            var key = CreateDiscoveryFileKey(serverId, path);
            var existing = FindNetworkFile(files, serverId, path);
            if (existing is not null)
            {
                if (autoCreatedDiscoveryFiles.TryGetValue(key, out var tracked) &&
                    ReferenceEquals(tracked.File, existing) &&
                    ReferenceEquals(tracked.Discovery, discovery) &&
                    !string.Equals(ReadString(existing, "content") ?? string.Empty, content, StringComparison.Ordinal))
                {
                    existing.Set("content", ContentJsonScalar.FromString(content));
                }
                continue;
            }

            var file = new ContentJsonObject()
                .Set("serverId", ContentJsonScalar.FromString(serverId))
                .Set("path", ContentJsonScalar.FromString(path))
                .Set("content", ContentJsonScalar.FromString(content));
            files.Add(file);
            autoCreatedDiscoveryFiles[key] = (file, discovery);
        }
    }

    private static Dictionary<string, string> ReadServerIdsByHostname(ContentJsonArray servers)
    {
        var serverIdsByHostname = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in servers.Items)
        {
            if (item.Value is not ContentJsonObject server)
                continue;
            var hostname = ReadString(server, "hostname")?.Trim();
            var id = ReadString(server, "id");
            if (!string.IsNullOrEmpty(hostname) && !string.IsNullOrEmpty(id))
                serverIdsByHostname.TryAdd(hostname, id);
        }
        return serverIdsByHostname;
    }

    private static ContentJsonObject? FindNetworkFile(
        ContentJsonArray files,
        string serverId,
        string path)
    {
        foreach (var item in files.Items)
        {
            if (item.Value is not ContentJsonObject file)
                continue;
            if (!string.Equals(ReadString(file, "serverId"), serverId, StringComparison.Ordinal))
                continue;
            var existingPath = ReadString(file, "path")?.Trim().Trim('/');
            if (string.Equals(existingPath, path, StringComparison.OrdinalIgnoreCase))
                return file;
        }
        return null;
    }

    private static string CreateDiscoveryFileKey(string serverId, string path) =>
        $"{serverId}\0{path}";

    private void EnsureJsonEditorForSelectedContentType(bool reloadValidEditor)
    {
        var document = SelectedContentType?.Registration is { } registration
            ? Workspace.FindDocumentBySection(registration.ManifestSection)
            : null;
        if (document is null)
        {
            JsonEditor = null;
            return;
        }

        if (!jsonEditors.TryGetValue(document.RelativePath, out var editor))
        {
            var sectionKey = ContentJsonSchemaCatalog.GetSectionKeyForDocument(
                document.RelativePath,
                document.SectionKey);
            editor = new ContentJsonEditorViewModel(
                document,
                ContentJsonSchemaCatalog.GetSchema(sectionKey),
                GetReferenceIds,
                OnJsonEditorChanged);
            jsonEditors[document.RelativePath] = editor;
            JsonEditor = editor;
            return;
        }

        if (reloadValidEditor && editor.IsValid)
            editor.ReloadFromDocument();
        JsonEditor = editor;
    }

    private void ReloadJsonEditorIfClean()
    {
        if (IsJsonMode && JsonEditor is { IsValid: true } editor)
            editor.ReloadFromDocument();
    }

    private void UpdateDiagnostics()
    {
        var combined = Workspace.Diagnostics.ToList();
        if (JsonEditor is { IsValid: false })
            combined.AddRange(JsonEditor.Diagnostics);
        Diagnostics = combined;
        UnlockGraph?.Refresh(Diagnostics);
        ActiveGraph?.Refresh(Diagnostics);
        ShowStructuredEditorCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(HasErrors));
        OnPropertyChanged(nameof(HasWarnings));
        OnPropertyChanged(nameof(ErrorCount));
        OnPropertyChanged(nameof(WarningCount));
        OnPropertyChanged(nameof(ValidationSummary));
    }

    private void NavigateToDiagnostic(ContentDiagnostic diagnostic)
    {
        if (string.IsNullOrWhiteSpace(diagnostic.SourceFile))
            return;
        var document = Workspace.FindDocument(diagnostic.SourceFile);
        if (document is null)
            return;
        var registration = registrations.FirstOrDefault(candidate =>
            string.Equals(
                Workspace.FindDocumentBySection(candidate.ManifestSection)?.RelativePath,
                document.RelativePath,
                StringComparison.OrdinalIgnoreCase));
        if (registration is null &&
            string.Equals(document.SectionKey, "network.connections", StringComparison.Ordinal))
        {
            registration = registrations.FirstOrDefault(candidate =>
                string.Equals(candidate.Identifier, "network.servers", StringComparison.Ordinal));
        }
        if (registration is null)
            return;
        var navigation = ContentTypes.FirstOrDefault(item =>
            ReferenceEquals(item.Registration, registration));
        if (navigation is null)
            return;

        IsUnlockGraphVisible = false;
        SearchText = string.Empty;
        if (!ReferenceEquals(SelectedContentType, navigation))
            SelectedContentType = navigation;
        else
            RebuildOverview(preserveSelection: false);

        if (!string.IsNullOrWhiteSpace(diagnostic.DefinitionId))
        {
            var definition = OverviewItems.FirstOrDefault(item =>
                string.Equals(item.Identity, diagnostic.DefinitionId, StringComparison.Ordinal));
            if (definition is not null)
                SelectedDefinition = definition;
        }

        SelectedPropertyPath = diagnostic.JsonPath;
        DefinitionEditor?.HighlightProperty(diagnostic.JsonPath);
        BalanceTable?.HighlightProperty(diagnostic.JsonPath);
        if (ActiveGraph is not null && ActiveGraph.SelectForDiagnostic(diagnostic))
        {
            if (EventRuleEditor is not null)
                EventRuleEditor.HighlightedPath = diagnostic.JsonPath;
            return;
        }
        if (EventRuleEditor is not null)
            EventRuleEditor.HighlightedPath = diagnostic.JsonPath;
    }

    private void NavigateToUnlockGraphTarget(UnlockGraphTarget target)
    {
        var navigation = ContentTypes.FirstOrDefault(item =>
            string.Equals(item.Registration.Identifier, target.ContentTypeIdentifier, StringComparison.OrdinalIgnoreCase));
        if (navigation is null)
            return;
        IsUnlockGraphVisible = false;
        SearchText = string.Empty;
        if (!ReferenceEquals(SelectedContentType, navigation))
            SelectedContentType = navigation;
        else
            RebuildOverview(preserveSelection: false);
        var definition = OverviewItems.FirstOrDefault(item =>
            string.Equals(item.Identity, target.DefinitionIdentity, StringComparison.Ordinal));
        SelectedDefinition = definition;
        SelectedPropertyPath = target.JsonPath;
        DefinitionEditor?.HighlightProperty(target.JsonPath);
        if (EventRuleEditor is not null)
            EventRuleEditor.HighlightedPath = target.JsonPath;
    }

    private void RebuildOverview(
        int? preferredIndex = null,
        string? preferredIdentity = null,
        bool preserveSelection = true)
    {
        var registration = SelectedContentType?.Registration;
        var entries = BuildOverview(registration);
        var previous = SelectedDefinition;
        var existingByNode = new Dictionary<ContentJsonNode, ContentOverviewItem>();
        foreach (var item in OverviewItems)
            existingByNode[item.Node] = item;

        var items = new List<ContentOverviewItem>(entries.Count);
        foreach (var entry in entries)
        {
            if (existingByNode.Remove(entry.Node, out var existing))
            {
                existing.Update(entry.Identity, entry.Title, entry.Columns, entry.Index);
                items.Add(existing);
            }
            else
            {
                items.Add(new ContentOverviewItem(
                    entry.Identity,
                    entry.Title,
                    entry.Columns,
                    entry.Node,
                    entry.Index));
            }
        }

        SyncOverviewItems(items);

        ContentOverviewItem? match = null;
        if (!string.IsNullOrEmpty(preferredIdentity))
        {
            match = items.FirstOrDefault(item =>
                string.Equals(item.Identity, preferredIdentity, StringComparison.Ordinal));
        }
        if (match is null && preferredIndex is int index && index >= 0)
            match = items.FirstOrDefault(item => item.Index == index);
        if (match is null && preserveSelection && previous is not null)
        {
            match = items.FirstOrDefault(item => ReferenceEquals(item, previous))
                ?? items.FirstOrDefault(item => ReferenceEquals(item.Node, previous.Node))
                ?? items.FirstOrDefault(item =>
                    string.Equals(item.Identity, previous.Identity, StringComparison.Ordinal));
        }
        if (match is null &&
            registration is { Multiplicity: ContentTypeMultiplicity.Single or ContentTypeMultiplicity.Nested } &&
            items.Count == 1)
        {
            match = items[0];
        }

        if (!ReferenceEquals(SelectedDefinition, match))
            SelectedDefinition = match;
    }

    private void SyncOverviewItems(IReadOnlyList<ContentOverviewItem> items)
    {
        for (var targetIndex = 0; targetIndex < items.Count; targetIndex++)
        {
            var item = items[targetIndex];
            var currentIndex = -1;
            for (var currentCandidate = targetIndex; currentCandidate < OverviewItems.Count; currentCandidate++)
            {
                if (ReferenceEquals(OverviewItems[currentCandidate], item))
                {
                    currentIndex = currentCandidate;
                    break;
                }
            }

            if (currentIndex < 0)
                OverviewItems.Insert(targetIndex, item);
            else if (currentIndex != targetIndex)
                OverviewItems.Move(currentIndex, targetIndex);
        }

        while (OverviewItems.Count > items.Count)
            OverviewItems.RemoveAt(OverviewItems.Count - 1);
    }

    private IReadOnlyList<OverviewEntry> BuildOverview(ContentTypeRegistration? registration)
    {
        if (registration is null)
            return [];
        var document = Workspace.FindDocumentBySection(registration.ManifestSection);
        if (document is null || !ContentJsonPath.TryResolve(document.Root, registration.JsonPath, out var container))
            return [];

        var items = new List<OverviewEntry>();
        if (registration.Multiplicity == ContentTypeMultiplicity.Collection)
        {
            if (container is not ContentJsonArray array)
                return [];
            for (var index = 0; index < array.Items.Count; index++)
            {
                var item = CreateOverviewEntry(registration, array.Items[index].Value, index);
                if (MatchesSearch(item, SearchText ?? string.Empty))
                    items.Add(item);
            }
        }
        else if (container is not null)
        {
            var item = CreateOverviewEntry(registration, container, -1);
            if (MatchesSearch(item, SearchText ?? string.Empty))
                items.Add(item);
        }

        return items;
    }

    private static OverviewEntry CreateOverviewEntry(
        ContentTypeRegistration registration,
        ContentJsonNode node,
        int index)
    {
        var obj = node as ContentJsonObject;
        var identity = registration.IdentityProperty is null
            ? string.Empty
            : ReadString(obj, registration.IdentityProperty);
        if (string.IsNullOrEmpty(identity))
            identity = index >= 0
                ? index.ToString(CultureInfo.InvariantCulture)
                : registration.Identifier;

        var title = registration.TitleProperty is null
            ? null
            : ReadDisplayString(obj, registration.TitleProperty);
        if (string.IsNullOrEmpty(title))
            title = identity;

        var columns = new List<ContentOverviewColumnValue>();
        if (registration.OverviewColumns.Count > 0)
        {
            foreach (var column in registration.OverviewColumns)
            {
                columns.Add(new ContentOverviewColumnValue(
                    column.Header,
                    ReadDisplayString(obj, column.Property)));
            }
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(registration.IdentityProperty))
                columns.Add(new ContentOverviewColumnValue("ID", identity));
            var titleProperty = registration.TitleProperty ?? registration.IdentityProperty;
            if (!string.IsNullOrWhiteSpace(titleProperty) &&
                !string.Equals(titleProperty, registration.IdentityProperty, StringComparison.Ordinal))
            {
                columns.Add(new ContentOverviewColumnValue("Title", ReadDisplayString(obj, titleProperty)));
            }
        }

        return new OverviewEntry(identity, title, columns, node, index);
    }

    private static bool MatchesSearch(OverviewEntry item, string searchText)
    {
        var query = searchText.Trim();
        if (query.Length == 0)
            return true;
        if (item.Identity.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return item.Columns.Any(column =>
            column.Value.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private sealed record OverviewEntry(
        string Identity,
        string Title,
        IReadOnlyList<ContentOverviewColumnValue> Columns,
        ContentJsonNode Node,
        int Index);

    private static string? ReadString(ContentJsonObject? obj, string? propertyName)
    {
        if (obj is null || string.IsNullOrWhiteSpace(propertyName))
            return null;
        return obj.FindProperty(propertyName)?.Value switch
        {
            ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar => scalar.StringValue,
            ContentJsonScalar scalar => scalar.RawText,
            _ => null
        };
    }

    private static string ReadDisplayString(ContentJsonObject? obj, string propertyName)
    {
        if (obj is null)
            return string.Empty;
        ContentJsonNode? node;
        if (propertyName.StartsWith('/'))
        {
            if (!ContentJsonPath.TryResolve(obj, propertyName, out node))
                return string.Empty;
        }
        else
        {
            node = obj.Get(propertyName);
        }

        return node switch
        {
            ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar => scalar.StringValue ?? string.Empty,
            ContentJsonScalar scalar => scalar.RawText,
            null => string.Empty,
            _ => node.Kind == ContentJsonNodeKind.Object ? "{}" : "[]"
        };
    }

    private bool CanCreateDefinition() =>
        SelectedContentType?.Registration is { Multiplicity: ContentTypeMultiplicity.Collection } registration &&
        TryGetCollection(registration, out _, out _);

    private bool CanDuplicateDefinition() =>
        SelectedContentType?.Registration is { Multiplicity: ContentTypeMultiplicity.Collection } registration &&
        SelectedDefinition is { Node: ContentJsonObject, Index: >= 0 } selected &&
        TryGetCollection(registration, out _, out var array) &&
        selected.Index < array.Items.Count;

    private bool CanDeleteDefinition() =>
        SelectedContentType?.Registration is { Multiplicity: ContentTypeMultiplicity.Collection } registration &&
        SelectedDefinition is { Index: >= 0 } selected &&
        TryGetCollection(registration, out _, out var array) &&
        selected.Index < array.Items.Count;

    private bool TryGetCollection(
        ContentTypeRegistration registration,
        out ContentDocument? document,
        out ContentJsonArray array)
    {
        document = Workspace.FindDocumentBySection(registration.ManifestSection);
        if (document is null ||
            !ContentJsonPath.TryResolve(document.Root, registration.JsonPath, out var node) ||
            node is not ContentJsonArray found)
        {
            array = null!;
            return false;
        }

        array = found;
        return true;
    }

    private void RefreshNavigationCounts()
    {
        foreach (var item in ContentTypes)
        {
            var registration = item.Registration;
            var document = Workspace.FindDocumentBySection(registration.ManifestSection);
            if (document is null ||
                !ContentJsonPath.TryResolve(document.Root, registration.JsonPath, out var node))
            {
                item.DefinitionCount = 0;
            }
            else if (registration.Multiplicity == ContentTypeMultiplicity.Collection)
            {
                item.DefinitionCount = node is ContentJsonArray array ? array.Items.Count : 0;
            }
            else
            {
                item.DefinitionCount = node is null ? 0 : 1;
            }
        }
    }

    private void NotifyStateChanged()
    {
        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(DirtyDocumentCount));
        OnPropertyChanged(nameof(DirtyDocumentPaths));
        OnPropertyChanged(nameof(HasErrors));
        OnPropertyChanged(nameof(HasWarnings));
        OnPropertyChanged(nameof(ErrorCount));
        OnPropertyChanged(nameof(WarningCount));
        OnPropertyChanged(nameof(ValidationSummary));
    }

    private bool CanMoveSelectedRule(int delta)
    {
        if (SelectedContentType?.Registration is not { SpecializedEditor: ContentSpecializedEditor.EventRule } registration ||
            SelectedDefinition is not { Index: >= 0 } selected ||
            !TryGetCollection(registration, out _, out var array))
        {
            return false;
        }

        var target = selected.Index + delta;
        return target >= 0 && target < array.Items.Count;
    }

    private void MoveSelectedRule(int delta)
    {
        if (SelectedContentType?.Registration is not { SpecializedEditor: ContentSpecializedEditor.EventRule } registration ||
            SelectedDefinition is not { Index: >= 0 } selected ||
            !TryGetCollection(registration, out _, out var array))
        {
            return;
        }

        var target = selected.Index + delta;
        if (target < 0 || target >= array.Items.Count)
            return;
        var item = array.Items[selected.Index];
        array.RemoveAt(selected.Index);
        array.Insert(target, item);
        AfterStructuralChange(target, selected.Identity);
        EventRuleEditor?.RefreshOrderState();
    }

    public IReadOnlyList<RuleChoice> GetReferenceChoices(ContentReferenceKind kind)
    {
        return kind switch
        {
            ContentReferenceKind.Unlock => ReadChoices(
                GetSectionRoot("narrative.unlocks"),
                "/unlocks",
                "name"),
            ContentReferenceKind.NarrativeEntry => ReadChoices(
                GetSectionRoot("narrative.entries"),
                "/entries",
                null),
            ContentReferenceKind.Discovery => ReadChoices(
                GetSectionRoot("narrative.discoveries"),
                "/discoveries",
                null),
            ContentReferenceKind.DialogueEntry => ReadChoices(
                GetSectionRoot("narrative.dialogues"),
                "/dialogues",
                "title"),
            ContentReferenceKind.Program => ReadChoices(
                GetSectionRoot("programs"),
                "/programs",
                "name"),
            ContentReferenceKind.Milestone => ReadMilestoneChoices(),
            _ => []
        };
    }

    private ContentJsonObject? GetSectionRoot(string section) =>
        Workspace.FindDocumentBySection(section)?.Root as ContentJsonObject;

    private IReadOnlyList<RuleChoice> ReadMilestoneChoices()
    {
        var document = Workspace.FindDocumentBySection("eventRules");
        if (document is null || !ContentJsonPath.TryResolve(document.Root, "/rules", out var node) ||
            node is not ContentJsonArray rules)
        {
            return [];
        }

        var choices = new List<RuleChoice>();
        foreach (var item in rules.Items)
        {
            if (item.Value is ContentJsonObject rule &&
                rule.Get("milestone") is ContentJsonScalar { Kind: ContentJsonNodeKind.Boolean, BooleanValue: true } &&
                rule.Get("id") is ContentJsonScalar { Kind: ContentJsonNodeKind.String } idScalar &&
                idScalar.StringValue is { Length: > 0 } id)
            {
                choices.Add(new RuleChoice(id, id));
            }
        }
        return choices;
    }

    private static IReadOnlyList<RuleChoice> ReadChoices(
        ContentJsonObject? root,
        string path,
        string? labelProperty)
    {
        if (root is null || !ContentJsonPath.TryResolve(root, path, out var node) || node is not ContentJsonArray array)
            return [];

        var choices = new List<RuleChoice>();
        foreach (var item in array.Items)
        {
            if (item.Value is not ContentJsonObject obj)
                continue;
            if (obj.Get("id") is not ContentJsonScalar { Kind: ContentJsonNodeKind.String } idScalar ||
                idScalar.StringValue is not { Length: > 0 } id)
            {
                continue;
            }
            var label = labelProperty is null
                ? id
                : obj.Get(labelProperty) is ContentJsonScalar { Kind: ContentJsonNodeKind.String } labelScalar &&
                  !string.IsNullOrWhiteSpace(labelScalar.StringValue)
                    ? labelScalar.StringValue!
                    : id;
            choices.Add(new RuleChoice(id, label));
        }
        return choices;
    }

    public IReadOnlyList<string> GetReferenceIds(string propertyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        var collections = propertyName switch
        {
            "unlockId" or "capabilityId" or "requiredUnlockIds" =>
                new[] { ("narrative.unlocks", "/unlocks") },
            "entryId" =>
                new[] { ("narrative.entries", "/entries"), ("narrative.dialogues", "/dialogues") },
            "discoveryId" =>
                new[] { ("narrative.discoveries", "/discoveries") },
            "programId" =>
                new[] { ("programs", "/programs") },
            "factionId" or "sellerFactionIds" or "enemies" =>
                new[] { ("factions", "/factions") },
            "companyId" or "companyReputation" =>
                new[] { ("activities.companies", "/companies") },
            "crimeId" =>
                new[] { ("activities.crimes", "/crimes") },
            "facilityId" or "allowedFacilityIds" =>
                new[] { ("activities.facilities", "/facilities") },
            "courseId" =>
                new[] { ("activities.courses", "/courses") },
            "serverId" or "from" or "to" or "homeServerId" =>
                new[] { ("network.servers", "/servers") },
            "hardwareId" =>
                new[] { ("hardware", "/hardware") },
            "augmentationId" or "prerequisites" =>
                new[] { ("augmentations", "/augmentations"), ("hardware", "/hardware") },
            _ => []
        };

        var ids = new List<string>();
        foreach (var (section, path) in collections)
            AddCollectionIds(section, path, "id", ids);

        if (propertyName is "hostname" or "hostnames")
            AddCollectionIds("network.servers", "/servers", "hostname", ids);

        return ids
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private void AddCollectionIds(string section, string path, string property, List<string> ids)
    {
        var document = Workspace.FindDocumentBySection(section);
        if (document is null ||
            !ContentJsonPath.TryResolve(document.Root, path, out var node) ||
            node is not ContentJsonArray array)
        {
            return;
        }

        foreach (var item in array.Items)
        {
            if (item.Value is ContentJsonObject obj &&
                obj.Get(property) is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar &&
                scalar.StringValue is { Length: > 0 } value)
            {
                ids.Add(value);
            }
        }
    }

}

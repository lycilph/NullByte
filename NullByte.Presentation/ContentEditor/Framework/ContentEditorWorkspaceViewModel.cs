using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.ContentEditor.Documents;
using System.Globalization;

namespace NullByte.Presentation.ContentEditor.Framework;

/// <summary>
/// Shared WPF-free editor workspace: content navigation, overview lists, common
/// definition editing, create/duplicate/delete operations, diagnostics and dirty state.
/// </summary>
public sealed partial class ContentEditorWorkspaceViewModel : ObservableObject
{
    private readonly ContentTypeRegistration[] registrations;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateDefinitionCommand))]
    public partial ContentTypeNavigationItem? SelectedContentType { get; set; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DuplicateDefinitionCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteDefinitionCommand))]
    public partial ContentOverviewItem? SelectedDefinition { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<ContentOverviewItem> OverviewItems { get; set; } = [];

    [ObservableProperty]
    public partial ContentDefinitionEditorViewModel? DefinitionEditor { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<ContentDiagnostic> Diagnostics { get; set; } = [];

    public ContentEditorWorkspaceViewModel(
        ContentPackWorkspace workspace,
        IEnumerable<ContentTypeRegistration> registrations)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(registrations);

        Workspace = workspace;
        this.registrations = registrations.ToArray();
        var duplicate = this.registrations
            .GroupBy(registration => registration.Identifier, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
            throw new ArgumentException($"Duplicate content type identifier '{duplicate.Key}'.", nameof(registrations));

        ContentTypes = this.registrations.Select(registration => new ContentTypeNavigationItem(registration)).ToArray();
        Diagnostics = workspace.Diagnostics;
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

    [RelayCommand]
    private void Validate()
    {
        Workspace.Validate();
        Diagnostics = Workspace.Diagnostics;
        OnPropertyChanged(nameof(HasErrors));
    }

    [RelayCommand(CanExecute = nameof(CanCreateDefinition))]
    private void CreateDefinition()
    {
        if (SelectedContentType?.Registration is not { } registration ||
            !TryGetCollection(registration, out _, out var array))
        {
            return;
        }

        var identity = NextUniqueId(array, registration, "new");
        var node = new ContentJsonObject();
        node.Add(registration.IdentityProperty!, ContentJsonScalar.FromString(identity));
        if (!string.IsNullOrWhiteSpace(registration.TitleProperty) &&
            !string.Equals(registration.TitleProperty, registration.IdentityProperty, StringComparison.Ordinal))
        {
            node.Add(registration.TitleProperty, ContentJsonScalar.FromString($"New {registration.DisplayName}"));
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
        var identity = NextUniqueId(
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
        RebuildOverview(preserveSelection: false);
    }

    partial void OnSearchTextChanged(string value)
    {
        RebuildOverview(preserveSelection: true);
    }

    partial void OnSelectedDefinitionChanged(ContentOverviewItem? value)
    {
        if (value is null)
        {
            DefinitionEditor = null;
            return;
        }

        if (DefinitionEditor is not null && ReferenceEquals(DefinitionEditor.Node, value.Node))
            return;

        DefinitionEditor = new ContentDefinitionEditorViewModel(value.Node, OnDefinitionEdited);
    }

    private void OnDefinitionEdited()
    {
        Workspace.Validate();
        Diagnostics = Workspace.Diagnostics;
        RefreshNavigationCounts();
        RebuildOverview(preserveSelection: true);
        NotifyStateChanged();
    }

    private void AfterStructuralChange(int? preferredIndex, string? preferredIdentity)
    {
        Workspace.Validate();
        Diagnostics = Workspace.Diagnostics;
        RefreshNavigationCounts();
        RebuildOverview(preferredIndex, preferredIdentity, preserveSelection: false);
        NotifyStateChanged();
    }

    private void RebuildOverview(
        int? preferredIndex = null,
        string? preferredIdentity = null,
        bool preserveSelection = true)
    {
        var registration = SelectedContentType?.Registration;
        var items = BuildOverview(registration);
        OverviewItems = items;

        ContentOverviewItem? match = null;
        if (!string.IsNullOrEmpty(preferredIdentity))
        {
            match = items.FirstOrDefault(item =>
                string.Equals(item.Identity, preferredIdentity, StringComparison.Ordinal));
        }
        if (match is null && preferredIndex is int index && index >= 0)
            match = items.FirstOrDefault(item => item.Index == index);
        if (match is null && preserveSelection && SelectedDefinition is { } previous)
        {
            match = items.FirstOrDefault(item => ReferenceEquals(item.Node, previous.Node))
                ?? items.FirstOrDefault(item =>
                    string.Equals(item.Identity, previous.Identity, StringComparison.Ordinal));
        }
        if (match is null &&
            registration is { Multiplicity: ContentTypeMultiplicity.Single or ContentTypeMultiplicity.Nested } &&
            items.Count == 1)
        {
            match = items[0];
        }

        SelectedDefinition = match;
    }

    private IReadOnlyList<ContentOverviewItem> BuildOverview(ContentTypeRegistration? registration)
    {
        if (registration is null)
            return [];
        var document = Workspace.FindDocumentBySection(registration.ManifestSection);
        if (document is null || !ContentJsonPath.TryResolve(document.Root, registration.JsonPath, out var container))
            return [];

        var items = new List<ContentOverviewItem>();
        if (registration.Multiplicity == ContentTypeMultiplicity.Collection)
        {
            if (container is not ContentJsonArray array)
                return [];
            for (var index = 0; index < array.Items.Count; index++)
            {
                var item = CreateOverviewItem(registration, array.Items[index].Value, index);
                if (MatchesSearch(item, SearchText ?? string.Empty))
                    items.Add(item);
            }
        }
        else if (container is not null)
        {
            var item = CreateOverviewItem(registration, container, -1);
            if (MatchesSearch(item, SearchText ?? string.Empty))
                items.Add(item);
        }

        return items;
    }

    private static ContentOverviewItem CreateOverviewItem(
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

        return new ContentOverviewItem(identity, title, columns, node, index);
    }

    private static bool MatchesSearch(ContentOverviewItem item, string searchText)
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
    }

    private static string NextUniqueId(ContentJsonArray array, ContentTypeRegistration registration, string baseId)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in array.Items)
        {
            if (item.Value is ContentJsonObject obj &&
                ReadString(obj, registration.IdentityProperty) is { Length: > 0 } existing)
            {
                used.Add(existing);
            }
        }

        var candidate = baseId;
        var suffix = 2;
        while (used.Contains(candidate))
        {
            candidate = string.Create(CultureInfo.InvariantCulture, $"{baseId}-{suffix}");
            suffix++;
        }

        return candidate;
    }
}

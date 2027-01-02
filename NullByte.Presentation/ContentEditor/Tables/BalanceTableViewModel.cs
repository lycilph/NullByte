using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Presentation.ContentEditor.Documents;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.ContentEditor.Tables;

/// <summary>
/// WPF-free view model for the Balance settings table. Rows follow the document's
/// property order and group headings are derived from leading comments.
/// </summary>
public sealed partial class BalanceTableViewModel : ObservableObject
{
    private readonly ContentPackWorkspace workspace;
    private readonly Action onChanged;
    private readonly List<GroupDescriptor> allGroups = [];
    private readonly Dictionary<string, BalanceRowViewModel> rowsByKey = new(StringComparer.Ordinal);

    public BalanceTableViewModel(ContentPackWorkspace workspace, Action onChanged)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(onChanged);
        this.workspace = workspace;
        this.onChanged = onChanged;
        Refresh();
    }

    public ObservableCollection<BalanceGroupViewModel> Groups { get; } = [];

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool SearchNoMatch { get; private set; }

    [ObservableProperty]
    public partial BalanceRowViewModel? SelectedRow { get; set; }

    public IReadOnlyList<BalanceRowViewModel> Rows =>
        Groups.SelectMany(group => group.Rows).ToArray();

    public void Refresh()
    {
        allGroups.Clear();
        var document = workspace.FindDocumentBySection("balance");
        if (document?.Root is ContentJsonObject root)
        {
            GroupDescriptor? current = null;
            foreach (var property in root.Properties)
            {
                var (heading, _) = BalanceComments.Split(property.LeadingComments);
                if (heading is not null)
                {
                    current = new GroupDescriptor(heading);
                    allGroups.Add(current);
                }
                else if (current is null)
                {
                    current = new GroupDescriptor(string.Empty);
                    allGroups.Add(current);
                }

                var key = property.Name;
                if (!rowsByKey.TryGetValue(key, out var row))
                {
                    row = new BalanceRowViewModel(property, OnRowEdited);
                    rowsByKey[key] = row;
                }
                else
                {
                    row.Sync(property);
                }

                current.Rows.Add(row);
            }
        }

        var currentKeys = allGroups
            .SelectMany(group => group.Rows)
            .Select(row => row.Key)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var stale in rowsByKey.Keys.Where(key => !currentKeys.Contains(key)).ToArray())
            rowsByKey.Remove(stale);

        var selectedKey = SelectedRow?.Key;
        RebuildVisibleGroups();
        SelectedRow = selectedKey is not null && rowsByKey.TryGetValue(selectedKey, out var selected)
            ? selected
            : null;
    }

    public bool HighlightProperty(string? jsonPath)
    {
        var name = ExtractPropertyName(jsonPath);
        BalanceRowViewModel? match = null;
        if (name is not null)
        {
            match = rowsByKey.GetValueOrDefault(name);
        }

        foreach (var row in rowsByKey.Values)
            row.IsHighlighted = ReferenceEquals(row, match);
        SelectedRow = match;
        return match is not null;
    }

    partial void OnSearchTextChanged(string value) => RebuildVisibleGroups();

    private void RebuildVisibleGroups()
    {
        var query = SearchText.Trim();
        Groups.Clear();
        foreach (var group in allGroups)
        {
            var rows = query.Length == 0
                ? (IReadOnlyList<BalanceRowViewModel>)group.Rows
                : group.Rows.Where(row => Matches(row, query)).ToArray();
            if (rows.Count > 0)
                Groups.Add(new BalanceGroupViewModel(group.Heading, rows));
        }

        SearchNoMatch = query.Length > 0 && Groups.Count == 0;
    }

    private static bool Matches(BalanceRowViewModel row, string query) =>
        row.Key.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        row.Description.Contains(query, StringComparison.OrdinalIgnoreCase);

    private void OnRowEdited(BalanceRowViewModel row)
    {
        SelectedRow = row;
        onChanged();
    }

    private static string? ExtractPropertyName(string? jsonPath)
    {
        if (string.IsNullOrWhiteSpace(jsonPath))
            return null;
        var lastSlash = jsonPath.LastIndexOf('/');
        var token = lastSlash >= 0 ? jsonPath[(lastSlash + 1)..] : jsonPath;
        return token
            .Replace("~1", "/", StringComparison.Ordinal)
            .Replace("~0", "~", StringComparison.Ordinal);
    }

    private sealed class GroupDescriptor(string heading)
    {
        public string Heading { get; } = heading;

        public List<BalanceRowViewModel> Rows { get; } = [];
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Content.Network;
using NullByte.Content.Progression;
using NullByte.ContentEditor.Services.Content;
using System.Collections.ObjectModel;

namespace NullByte.ContentEditor.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject
{
    private readonly Dictionary<string, ObservableCollection<CatalogRow>> catalogs = CreateSampleCatalogs();
    private readonly IContentSessionService? contentSession;
    private string? selectedProblemPath;

    public ObservableCollection<CatalogRow> FilteredRows { get; } = [];
    public ObservableCollection<CatalogDetailSectionViewModel> CurrentDetailSections { get; } = [];
    public CatalogDefinition? CurrentCatalog { get; private set; }
    public bool HasCatalogDefinition => CurrentCatalog is not null;

    [ObservableProperty]
    private string selectedCategory = "Servers";

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private CatalogRow? selectedRow;

    [ObservableProperty]
    private string catalogTitle = "Servers";

    [ObservableProperty]
    private string catalogSubtitle = "network.json · representative excerpt";

    [ObservableProperty]
    private string resultCountText = string.Empty;

    [ObservableProperty]
    private string selectedFilterId = "All";

    [ObservableProperty]
    private string selectedSortId = "Hostname";

    // Compatibility aliases retained for existing network-specific callers and tests.
    public string NetworkFacet
    {
        get => SelectedFilterId;
        set => SelectedFilterId = value;
    }

    public string NetworkSort
    {
        get => SelectedSortId;
        set => SelectedSortId = value;
    }

    [ObservableProperty]
    private bool sortDescending;

    public bool IsNetworkCatalog => SelectedCategory is "Servers" or "Connections";
    public IReadOnlyList<ContentProblem> SelectedProblems => contentSession?.Problems
        .Where(problem => problem.FileKey == CurrentFileKey && problem.ItemId is not null
            && problem.ItemId.Equals(SelectedRow?.Id, StringComparison.OrdinalIgnoreCase))
        .ToArray() ?? [];
    private string CurrentFileKey => SelectedCategory switch
    {
        "Servers" or "Connections" => "network",
        "Capabilities" or "Programs" or "Systems" or "Milestones" => "progression",
        _ => string.Empty
    };
    public string SelectedProblemPath => selectedProblemPath ?? SelectedProblems.FirstOrDefault()?.Path ?? string.Empty;
    public bool IsServerCatalog => SelectedCategory == "Servers";
    public bool IsConnectionCatalog => SelectedCategory == "Connections";
    public string SelectedRowSubtitle => SelectedRow is null ? string.Empty : $"{SelectedRow.Kind} · {SelectedRow.State}";

    public WorkspaceViewModel(IContentSessionService? contentSession = null)
    {
        this.contentSession = contentSession;
        if (contentSession is not null)
        {
            contentSession.SessionChanged += OnContentSessionChanged;
            contentSession.ProblemsChanged += OnProblemsChanged;
        }
        InitializeDetail();
        SelectCategory("Servers");
    }

    partial void OnSearchTextChanged(string value) => RefreshRows();
    partial void OnSelectedFilterIdChanged(string value) => RefreshRows();
    partial void OnSelectedSortIdChanged(string value) => RefreshRows();
    partial void OnSortDescendingChanged(bool value) => RefreshRows();

    partial void OnSelectedRowChanged(CatalogRow? value)
    {
        OnPropertyChanged(nameof(SelectedRowSubtitle));
        Detail.Select(value);
        ProgressionDetail.Select(value);
        ProgressionCatalogDetail.Select(value);
        selectedProblemPath = null;
        OnPropertyChanged(nameof(SelectedProblems));
        OnPropertyChanged(nameof(SelectedProblemPath));
        RefreshJsonPreview();
    }

    [RelayCommand]
    private void SelectCategory(string category)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        if (!catalogs.TryGetValue(category, out var rows))
            return;

        SelectedCategory = category;
        CurrentCatalog = CatalogDefinitionRegistry.TryGet(category, out var definition) ? definition : null;
        OnPropertyChanged(nameof(CurrentCatalog));
        OnPropertyChanged(nameof(HasCatalogDefinition));
        CurrentDetailSections.Clear();
        if (CurrentCatalog is not null)
        {
            foreach (var section in CurrentCatalog.DetailSections)
                CurrentDetailSections.Add(new CatalogDetailSectionViewModel(section));
        }

        SearchText = string.Empty;
        SelectedFilterId = "All";
        SelectedSortId = category switch
        {
            "Connections" => "From",
            "Servers" => "Hostname",
            _ => "Id"
        };
        SortDescending = false;
        OnPropertyChanged(nameof(IsNetworkCatalog));
        OnPropertyChanged(nameof(IsServerCatalog));
        OnPropertyChanged(nameof(IsConnectionCatalog));
        CatalogTitle = category;
        CatalogSubtitle = category switch
        {
            "Servers" or "Connections" => contentSession is null
                ? "network.json · presentation-only sample"
                : "network.json · active content package",
            "Milestones" or "Capabilities" or "Programs" or "Systems" => contentSession is null
                ? "progression.json · presentation-only sample"
                : "progression.json · active content package",
            "Facilities" or "Courses" or "Companies" or "Crimes" => "Presentation-only sample · activities.json",
            "Balance settings" => "Presentation-only sample · balance.json",
            "Factions" => "Presentation-only sample · factions.json",
            "Augmentations" => "Presentation-only sample · augmentations.json",
            "Manifest" => "manifest.json · read-only content metadata",
            _ => "Presentation-only sample · narrative/*.json"
        };

        RefreshRows();
    }

    public void NavigateToProblem(ContentProblem problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        var category = problem.FileKey switch
        {
            "network" => problem.Path.StartsWith("connections[", StringComparison.Ordinal) ? "Connections" : "Servers",
            "progression" when problem.Path.StartsWith("capabilities[", StringComparison.Ordinal) => "Capabilities",
            "progression" when problem.Path.StartsWith("programs[", StringComparison.Ordinal) => "Programs",
            "progression" when problem.Path.StartsWith("systems[", StringComparison.Ordinal) => "Systems",
            "progression" when problem.Path.StartsWith("milestones[", StringComparison.Ordinal) => "Milestones",
            _ => string.Empty
        };
        if (category.Length == 0)
            return;
        SelectCategoryCommand.Execute(category);

        if (problem.ItemId is not null)
        {
            var row = FilteredRows.FirstOrDefault(item =>
                item.Id.Equals(problem.ItemId, StringComparison.OrdinalIgnoreCase));
            if (row is not null)
                SelectedRow = row;
        }

        selectedProblemPath = problem.Path;
        OnPropertyChanged(nameof(SelectedProblems));
        OnPropertyChanged(nameof(SelectedProblemPath));
    }

    private void OnProblemsChanged(object? sender, EventArgs e)
    {
        RefreshRows();
        OnPropertyChanged(nameof(SelectedProblems));
        OnPropertyChanged(nameof(SelectedProblemPath));
    }

    private void OnContentSessionChanged(object? sender, EventArgs e)
    {
        RefreshRows();
        RefreshJsonPreview();
    }

    private void RefreshRows()
    {
        var rows = GetCurrentRows();
        if (contentSession is not null && SelectedCategory == "Servers")
            CatalogSubtitle = $"network.json · {rows.Count} servers";
        else if (contentSession is not null && SelectedCategory == "Connections")
            CatalogSubtitle = $"network.json · {rows.Count} connections";
        var query = SearchText.Trim();
        IEnumerable<CatalogRow> filtered = rows.Where(row => string.IsNullOrEmpty(query)
            || row.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Primary.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Secondary.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Ports.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Connections.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.References.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Validation.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.State.Contains(query, StringComparison.OrdinalIgnoreCase));

        if (CurrentCatalog is not null)
            filtered = filtered.Where(MatchesCurrentFilter);

        filtered = SortCurrentRows(filtered);

        var previouslySelectedId = Detail?.SelectedItemId is { Length: > 0 } detailId
            ? detailId
            : SelectedRow?.Id;
        var result = filtered.ToArray();
        FilteredRows.Clear();
        foreach (var row in result)
            FilteredRows.Add(row);

        ResultCountText = $"{FilteredRows.Count} items";
        var preservedSelection = previouslySelectedId is null
            ? null
            : FilteredRows.FirstOrDefault(row => row.Id.Equals(previouslySelectedId, StringComparison.OrdinalIgnoreCase));
        if (preservedSelection is not null)
            SelectedRow = preservedSelection;
        else if (SelectedRow is null || !FilteredRows.Contains(SelectedRow))
            SelectedRow = FilteredRows.FirstOrDefault();
        else
            OnPropertyChanged(nameof(SelectedRowSubtitle));

        RefreshJsonPreview();
    }

    private IReadOnlyList<CatalogRow> GetCurrentRows()
    {
        if (contentSession is not null && SelectedCategory is "Capabilities" or "Programs" or "Systems" or "Milestones")
        {
            if (contentSession.WorkingCopy.Files.TryGetValue("progression", out var progressionDraft)
                && progressionDraft.CurrentDefinition is ProgressionContentDefinition progression)
                return GetProgressionRows(progression);
            return [];
        }

        if (contentSession is null || !IsNetworkCatalog)
            return catalogs.TryGetValue(SelectedCategory, out var sampleRows) ? sampleRows : [];

        if (contentSession.WorkingCopy.GetFile("network").CurrentDefinition is not NetworkContentDefinition network)
            return [];

        var errors = contentSession.Problems.Where(problem => problem.FileKey == "network").ToArray();
        var networkDraft = contentSession.WorkingCopy.GetFile("network");
        if (SelectedCategory == "Servers")
        {
            var connectionsByServer = network.Connections
                .SelectMany(connection => new[]
                {
                    (Server: connection.From, Other: connection.To),
                    (Server: connection.To, Other: connection.From)
                })
                .GroupBy(item => item.Server, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.Select(item => item.Other).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                    StringComparer.OrdinalIgnoreCase);

            return network.Servers.Select((server, index) =>
            {
                var itemErrors = errors.Where(error => error.Path.StartsWith($"servers[{index}]", StringComparison.Ordinal)
                    || (server.IsHomeServer && error.Path == "servers")).ToArray();
                var isDraft = networkDraft.IsDirty
                    && (networkDraft.DirtyItemIds.Count == 0 || networkDraft.DirtyItemIds.Contains(server.Hostname));
                var adjacent = connectionsByServer.TryGetValue(server.Hostname, out var neighbors)
                    ? string.Join(" · ", neighbors.Order(StringComparer.OrdinalIgnoreCase))
                    : "—";
                var ports = server.Ports.Count == 0 ? "—" : string.Join(" · ", server.Ports);
                var state = string.Join(" · ", new[]
                {
                    server.IsHomeServer ? "Home" : string.Empty,
                    isDraft ? "● Draft" : string.Empty
                }.Where(value => value.Length > 0));
                if (state.Length == 0)
                    state = itemErrors.Length == 0 ? "✓ Valid" : $"✕ {itemErrors.Length} errors";

                return new CatalogRow(
                    server.Hostname,
                    FormatMoney(server.MaximumMoney),
                    ports,
                    state,
                    "Server",
                    FormatMoney(server.MaximumMoney),
                    server.BaseDifficulty.ToString("0.##"),
                    server.RequiredHackingLevel.ToString(),
                    $"{server.MaximumRam:0.##} GB",
                    ports,
                    adjacent,
                    $"{connectionsByServer.GetValueOrDefault(server.Hostname, []).Length} connection(s)",
                    FormatValidation(itemErrors),
                    "{ }")
                {
                    IsDraft = isDraft,
                    SortValue = NetworkSort switch
                    {
                        "Money" => server.MaximumMoney,
                        "Difficulty" => server.BaseDifficulty,
                        "Hacking level" => server.RequiredHackingLevel,
                        "RAM" => server.MaximumRam,
                        _ => 0
                    }
                };
            }).ToArray();
        }

        return network.Connections.Select((connection, index) =>
        {
            var itemErrors = errors.Where(error => error.Path.StartsWith($"connections[{index}]", StringComparison.Ordinal)).ToArray();
            var id = $"{connection.From} → {connection.To}";
            var isDraft = networkDraft.IsDirty
                && (networkDraft.DirtyItemIds.Count == 0 || networkDraft.DirtyItemIds.Contains(id));
            var state = isDraft ? "● Draft" : itemErrors.Length == 0 ? "✓ Valid" : $"✕ {itemErrors.Length} errors";
            return new CatalogRow(
                id,
                connection.From,
                connection.To,
                state,
                "Connection",
                "—",
                "—",
                "—",
                "—",
                "—",
                $"{connection.From} ↔ {connection.To}",
                "Network connection",
                FormatValidation(itemErrors),
                "{ }")
            {
                IsDraft = isDraft
            };
        }).ToArray();
    }

    private IReadOnlyList<CatalogRow> GetProgressionRows(ProgressionContentDefinition progression)
    {
        var draft = contentSession!.WorkingCopy.GetFile("progression");
        var errors = contentSession.Problems.Where(problem => problem.FileKey == "progression").ToArray();
        if (SelectedCategory == "Capabilities")
        {
            return (progression.Capabilities ?? []).Select((capability, index) =>
            {
                if (capability is null) return null;
                var prefix = "capabilities[" + index + "]";
                var itemErrors = errors.Where(problem => problem.Path.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
                var grants = (progression.Programs ?? []).Count(program => program?.GrantedCapabilityIds?.Contains(capability.Id) == true)
                    + (progression.Milestones ?? []).Count(milestone => milestone?.GrantedCapabilityIds?.Contains(capability.Id) == true)
                    + (progression.Systems ?? []).Count(system => system?.CapabilityIds?.Contains(capability.Id) == true);
                var isDraft = draft.IsDirty && (draft.DirtyItemIds.Count == 0 || draft.DirtyItemIds.Contains(capability.Id));
                var state = isDraft ? "● Draft" : itemErrors.Length == 0 ? "✓ Valid" : "✕ " + itemErrors.Length + " errors";
                return new CatalogRow(capability.Id, capability.Name, capability.Description, state, "Capability",
                    "—", "—", "—", "—", "—", "—", grants + " grant/reference(s)",
                    FormatValidation(itemErrors), "{ }")
                { IsDraft = isDraft };
            })
                .Where(row => row is not null).Cast<CatalogRow>().ToArray();
        }

        if (SelectedCategory == "Programs")
        {
            return (progression.Programs ?? []).Select((program, index) =>
            {
                if (program is null) return null;
                var prefix = "programs[" + index + "]";
                var itemErrors = errors.Where(problem => problem.Path.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
                var grants = (program.GrantedCapabilityIds ?? []).Count;
                var isDraft = draft.IsDirty && (draft.DirtyItemIds.Count == 0 || draft.DirtyItemIds.Contains(program.Id));
                var state = isDraft ? "● Draft" : itemErrors.Length == 0 ? "✓ Valid" : "✕ " + itemErrors.Length + " errors";
                var price = "$" + program.Price.ToString("N0");
                return new CatalogRow(program.Id, program.Name, price, state, "Program", price,
                    "—", "—", "—", "—", "—", grants + " capability grant(s)",
                    FormatValidation(itemErrors), "{ }")
                { IsDraft = isDraft, SortValue = (double)program.Price };
            })
            .Where(row => row is not null).Cast<CatalogRow>().ToArray();
        }

        if (SelectedCategory == "Systems")
        {
            return (progression.Systems ?? []).Select((system, index) =>
            {
                if (system is null) return null;
                var prefix = "systems[" + index + "]";
                var itemErrors = errors.Where(problem => problem.Path.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
                var capabilityIds = (system.CapabilityIds ?? []).Where(id => id is not null)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var capabilities = capabilityIds.Count;
                var programs = (progression.Programs ?? []).Count(program =>
                    program?.GrantedCapabilityIds?.Any(id => id is not null && capabilityIds.Contains(id)) == true);
                var isDraft = draft.IsDirty && (draft.DirtyItemIds.Count == 0 || draft.DirtyItemIds.Contains(system.Id));
                var state = isDraft ? "● Draft" : itemErrors.Length == 0 ? "✓ Valid" : "✕ " + itemErrors.Length + " errors";
                return new CatalogRow(system.Id, system.Name, programs + " related program(s)", state, "System",
                    "—", "—", "—", "—", "—", "—", capabilities + " capability(ies)",
                    FormatValidation(itemErrors), "{ }")
                { IsDraft = isDraft };
            }).Where(row => row is not null).Cast<CatalogRow>().ToArray();
        }

        return (progression.Milestones ?? []).Select((milestone, index) =>
        {
            if (milestone is null) return null;
            var prefix = "milestones[" + index + "]";
            var itemErrors = errors.Where(problem => problem.Path.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            var filterSummary = string.Join(" · ", (milestone.Filters ?? [])
                .Where(filter => filter is not null)
                .Select(filter => filter!.Field + " " + filter.Operator + " " + filter.Value.ToString()));
            var grants = (milestone.GrantedCapabilityIds ?? []).Count;
            var isDraft = draft.IsDirty && (draft.DirtyItemIds.Count == 0 || draft.DirtyItemIds.Contains(milestone.Id));
            var state = isDraft ? "● Draft" : itemErrors.Length == 0 ? "✓ Valid" : "✕ " + itemErrors.Length + " errors";
            var references = grants + " capability grant(s)" +
                (string.IsNullOrWhiteSpace(milestone.NarrativeEventId) ? string.Empty : " · " + milestone.NarrativeEventId);
            return new CatalogRow(milestone.Id, milestone.FactId,
                filterSummary.Length == 0 ? "No payload filters" : filterSummary,
                state, "Milestone", "—", "—", "—", "—", "—", "—", references,
                FormatValidation(itemErrors), "{ }")
            { IsDraft = isDraft };
        }).Where(row => row is not null).Cast<CatalogRow>().ToArray();
    }

    private bool MatchesCurrentFilter(CatalogRow row)
    {
        if (SelectedFilterId == "All")
            return true;

        if (IsNetworkCatalog)
        {
            if (SelectedCategory == "Servers")
            {
                return SelectedFilterId switch
                {
                    "Home server" => row.State.Contains("Home", StringComparison.Ordinal),
                    "With ports" => row.Ports != "—",
                    "Without ports" => row.Ports == "—",
                    "Connected" => !row.References.StartsWith("0 ", StringComparison.Ordinal),
                    "Orphaned" => row.References.StartsWith("0 ", StringComparison.Ordinal),
                    "Drafts" => IsDraftRow(row),
                    "Invalid" => row.Validation.StartsWith("✕", StringComparison.Ordinal),
                    _ => true
                };
            }

            return SelectedFilterId switch
            {
                "Drafts" => IsDraftRow(row),
                "Invalid" => row.Validation.StartsWith("✕", StringComparison.Ordinal),
                _ => true
            };
        }

        return SelectedFilterId switch
        {
            "Drafts" => IsDraftRow(row),
            "Invalid" => row.Validation.StartsWith("✕", StringComparison.Ordinal),
            _ => true
        };
    }

    private IEnumerable<CatalogRow> SortCurrentRows(IEnumerable<CatalogRow> rows)
    {
        if (IsNetworkCatalog)
            return SortNetworkRows(rows);

        IOrderedEnumerable<CatalogRow> sorted = SelectedSortId switch
        {
            "Primary" => rows.OrderBy(row => row.Primary, StringComparer.OrdinalIgnoreCase),
            "Secondary" => rows.OrderBy(row => row.Secondary, StringComparer.OrdinalIgnoreCase),
            _ => rows.OrderBy(row => row.Id, StringComparer.OrdinalIgnoreCase)
        };

        return SortDescending ? sorted.Reverse() : sorted;
    }

    private IEnumerable<CatalogRow> SortNetworkRows(IEnumerable<CatalogRow> rows)
    {
        IOrderedEnumerable<CatalogRow> sorted = SelectedCategory == "Connections"
            ? SelectedSortId == "To"
                ? rows.OrderBy(row => row.Secondary, StringComparer.OrdinalIgnoreCase)
                : rows.OrderBy(row => row.Primary, StringComparer.OrdinalIgnoreCase)
            : SelectedSortId switch
            {
                "Money" => rows.OrderBy(row => NumericValue(row.SortValue, row.Money)).ThenBy(row => row.Id, StringComparer.OrdinalIgnoreCase),
                "Difficulty" => rows.OrderBy(row => NumericValue(row.SortValue, row.Difficulty)).ThenBy(row => row.Id, StringComparer.OrdinalIgnoreCase),
                "Hacking level" => rows.OrderBy(row => NumericValue(row.SortValue, row.Level)).ThenBy(row => row.Id, StringComparer.OrdinalIgnoreCase),
                "RAM" => rows.OrderBy(row => NumericValue(row.SortValue, row.Ram)).ThenBy(row => row.Id, StringComparer.OrdinalIgnoreCase),
                _ => rows.OrderBy(row => row.Id, StringComparer.OrdinalIgnoreCase)
            };

        return SortDescending ? sorted.Reverse() : sorted;
    }

    private static double NumericValue(double sourceValue, string displayValue)
    {
        if (sourceValue != 0)
            return sourceValue;

        var normalized = displayValue.Replace("$", string.Empty, StringComparison.Ordinal)
            .Replace(",", string.Empty, StringComparison.Ordinal)
            .Replace(" GB", string.Empty, StringComparison.Ordinal);
        return double.TryParse(normalized, out var value) ? value : 0;
    }

    private static bool IsDraftRow(CatalogRow row) =>
        row.IsDraft || row.State.Contains("draft", StringComparison.OrdinalIgnoreCase);

    private static string FormatMoney(double value) => "$" + value.ToString("N0");

    private static string FormatValidation(IReadOnlyCollection<ContentProblem> errors) =>
        errors.Count == 0 ? "✓ Valid" : $"✕ {errors.Count} error(s): {errors.First().Message}";

    private static Dictionary<string, ObservableCollection<CatalogRow>> CreateSampleCatalogs()
    {
        static CatalogRow Row(string id, string primary, string secondary, string state, string kind,
            string money = "—", string difficulty = "—", string level = "—", string ram = "—",
            string ports = "—", string connections = "—", string references = "—", string validation = "✓ Valid",
            string json = """{ }""") =>
            new(id, primary, secondary, state, kind, money, difficulty, level, ram, ports, connections,
                references, validation, json);

        return new Dictionary<string, ObservableCollection<CatalogRow>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Servers"] = new()
            {
                Row("tidelane-exchange", "$625,000", "http · sql · ssh", "NEW · draft", "Server", "$625,000", "13", "26", "16 GB", "http · sql · ssh", "harbor → tidelane-exchange", "Connection: harbor → tidelane-exchange", "● Draft · awaiting validation", """{ "hostname": "tidelane-exchange", "maxMoney": 625000, "difficulty": 13 }"""),
                Row("home", "$0", "—", "Anchor", "Server", "$0", "0", "1", "8 GB", "—", "home → n00dles", "Connections: n00dles, kiosk-04, campus-wifi", "✓ Valid", """{ "hostname": "home", "maxMoney": 0 }"""),
                Row("n00dles", "$50,000", "—", "✓ Valid", "Server", "$50,000", "3", "1", "4 GB", "—", "n00dles → foodnstuff", "Connection: home → n00dles", "✓ Valid", """{ "hostname": "n00dles", "maxMoney": 50000 }"""),
                Row("foodnstuff", "$100,000", "—", "✓ Valid", "Server", "$100,000", "5", "5", "8 GB", "—", "foodnstuff → sigma-cosmetics", "Connection: n00dles → foodnstuff", "✓ Valid", """{ "hostname": "foodnstuff", "maxMoney": 100000 }"""),
                Row("sigma-cosmetics", "$150,000", "smtp", "✓ Valid", "Server", "$150,000", "7", "10", "8 GB", "smtp", "sigma-cosmetics → joesguns", "Connection: foodnstuff → sigma-cosmetics", "✓ Valid", """{ "hostname": "sigma-cosmetics", "ports": ["smtp"] }"""),
                Row("joesguns", "$250,000", "http · sql", "✓ Valid", "Server", "$250,000", "9", "15", "16 GB", "http · sql", "joesguns → harbor", "Connection: sigma-cosmetics → joesguns", "✓ Valid", """{ "hostname": "joesguns", "ports": ["http", "sql"] }"""),
                Row("harbor", "$425,000", "sql · ssh", "✓ Valid", "Server", "$425,000", "11", "22", "16 GB", "sql · ssh", "harbor → ledgerline", "Connection: joesguns → harbor", "✓ Valid", """{ "hostname": "harbor", "ports": ["sql", "ssh"] }"""),
                Row("ledgerline", "$1,150,000", "ssh · ftp", "✓ Valid", "Server", "$1,150,000", "19", "48", "32 GB", "ssh · ftp", "harbor → ledgerline", "Connection: harbor → ledgerline", "✓ Valid", """{ "hostname": "ledgerline", "ports": ["ssh", "ftp"] }""")
            },
            ["Connections"] = new()
            {
                Row("harbor → tidelane-exchange", "harbor", "tidelane-exchange", "NEW · draft", "Connection", connections: "harbor ↔ tidelane-exchange", references: "Server: tidelane-exchange", validation: "● Draft", json: """{ "from": "harbor", "to": "tidelane-exchange" }"""),
                Row("home → n00dles", "home", "n00dles", "✓ Valid", "Connection", connections: "home ↔ n00dles", json: """{ "from": "home", "to": "n00dles" }"""),
                Row("joesguns → harbor", "joesguns", "harbor", "✓ Valid", "Connection", connections: "joesguns ↔ harbor", json: """{ "from": "joesguns", "to": "harbor" }""")
            },
            ["Milestones"] = new()
            {
                Row("expansion.market.first-tidelane-hack", "server.hack-completed", "succeeded=true · targetHostname=tidelane-exchange", "NEW · draft", "Milestone", references: "Grants market.inspect", validation: "● Draft", json: """{ "id": "expansion.market.first-tidelane-hack", "factId": "server.hack-completed" }"""),
                Row("tutorial.network.first-hack", "server.hack-completed", "succeeded=true", "✓ Valid", "Milestone", references: "Grants files.navigation, files.read, files.manage", json: """{ "id": "tutorial.network.first-hack" }"""),
                Row("tutorial.expansion.first-cloud-server", "cloud.server-purchased", "—", "⚠ Warning", "Milestone", references: "No capabilities granted", validation: "⚠ Grants an empty list", json: """{ "id": "tutorial.expansion.first-cloud-server", "grants": [] }""")
            },
            ["Capabilities"] = new()
            {
                Row("market.inspect", "Inspect market", "Authored data only", "NEW · draft", "Capability", references: "Granted by expansion.market.first-tidelane-hack", validation: "⚠ Unwired verb", json: """{ "id": "market.inspect", "name": "Inspect market" }"""),
                Row("network.scan", "Network scan", "Discover connected hosts", "✓ Valid", "Capability", json: """{ "id": "network.scan" }"""),
                Row("server.root-access", "Root access", "Open ports and NUKE", "✓ Valid", "Capability", json: """{ "id": "server.root-access" }""")
            },
            ["Programs"] = new()
            {
                Row("httpworm", "HTTP port opener", "$500,000", "✓ Valid", "Program", json: """{ "id": "httpworm" }"""),
                Row("sqlinject", "SQL port opener", "$1,500,000", "✓ Valid", "Program", json: """{ "id": "sqlinject" }""")
            },
            ["Systems"] = new(),
            ["Facilities"] = new()
            {
                Row("rothman-university", "university", "Experience ×1 · cost ×1", "✓ Valid", "Facility", json: """{ "name": "rothman-university", "kind": "university", "experienceMultiplier": 1, "costMultiplier": 1 }"""),
                Row("summit-university", "university", "Experience ×2 · cost ×3", "✓ Valid", "Facility", json: """{ "name": "summit-university", "kind": "university", "experienceMultiplier": 2, "costMultiplier": 3 }"""),
                Row("iron-gym", "gym", "Experience ×1 · cost ×1", "✓ Valid", "Facility", json: """{ "name": "iron-gym", "kind": "gym" }"""),
                Row("powerhouse-gym", "gym", "Experience ×2 · cost ×4", "✓ Valid", "Facility", json: """{ "name": "powerhouse-gym", "kind": "gym" }""")
            },
            ["Courses"] = new()
            {
                Row("computer-science", "university", "Hacking XP · 0.5/sec · Rothman only", "✓ Valid", "Course", json: """{ "name": "computer-science", "kind": "university", "costPerSecond": 0 }"""),
                Row("algorithms", "university", "Hacking XP · 2/sec · $40/sec", "✓ Valid", "Course", json: """{ "name": "algorithms", "costPerSecond": 40 }"""),
                Row("management", "university", "Charisma XP · 1/sec · $40/sec", "✓ Valid", "Course", json: """{ "name": "management", "costPerSecond": 40 }"""),
                Row("leadership", "university", "Charisma XP · 2/sec · $80/sec", "✓ Valid", "Course", json: """{ "name": "leadership", "costPerSecond": 80 }"""),
                Row("strength", "gym", "Strength XP · 1/sec · $30/sec", "✓ Valid", "Course", json: """{ "name": "strength", "kind": "gym" }"""),
                Row("defense", "gym", "Defense XP · 1/sec · $30/sec", "✓ Valid", "Course", json: """{ "name": "defense", "kind": "gym" }"""),
                Row("dexterity", "gym", "Dexterity XP · 1/sec · $30/sec", "✓ Valid", "Course", json: """{ "name": "dexterity", "kind": "gym" }"""),
                Row("agility", "gym", "Agility XP · 1/sec · $30/sec", "✓ Valid", "Course", json: """{ "name": "agility", "kind": "gym" }""")
            },
            ["Companies"] = new()
            {
                Row("pixelworks", "Software and security careers", "Company activities · ranks and reputation", "✓ Valid", "Company", json: """{ "name": "pixelworks", "careers": [ ... ] }"""),
                Row("ironclad-systems", "Corporate careers", "Company activities · ranks and reputation", "✓ Valid", "Company", json: """{ "name": "ironclad-systems", "careers": [ ... ] }"""),
                Row("meridian-dynamics", "Corporate careers", "Company activities · ranks and reputation", "✓ Valid", "Company", json: """{ "name": "meridian-dynamics", "careers": [ ... ] }""")
            },
            ["Crimes"] = new()
            {
                Row("shoplift", "Low-risk crime", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "shoplift" }"""),
                Row("rob-store", "Store robbery", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "rob-store" }"""),
                Row("mug", "Street crime", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "mug" }"""),
                Row("larceny", "Property crime", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "larceny" }"""),
                Row("deal-drugs", "Organized crime", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "deal-drugs" }"""),
                Row("grand-theft-auto", "High-risk crime", "Crime activity · success and reward configuration", "✓ Valid", "Crime", json: """{ "name": "grand-theft-auto" }""")
            },
            ["Balance settings"] = new()
            {
                Row("hackChanceSkillFactor", "1.75", "Player hacking skill contribution to hack chance", "Configuration", "Balance setting", json: """{ "hackChanceSkillFactor": 1.75 }"""),
                Row("hackingChanceMultiplier", "1", "Global hacking success chance multiplier", "Configuration", "Balance setting", json: """{ "hackingChanceMultiplier": 1 }"""),
                Row("hackBalanceFactor", "240", "Divisor for money stolen per successful thread", "Configuration", "Balance setting", json: """{ "hackBalanceFactor": 240 }""")
            },
            ["Factions"] = new()
            {
                Row("ghostline", "Network operators", "Hacking · field work", "✓ Valid", "Faction", json: """{ "name": "ghostline", "requirements": { "hackingLevel": 50 } }"""),
                Row("nightwatch", "Network auditors", "Hacking · field work", "✓ Valid", "Faction", json: """{ "name": "nightwatch" }"""),
                Row("blackice-circle", "Blackice operators", "Hacking · field · security", "✓ Valid", "Faction", json: """{ "name": "blackice-circle" }"""),
                Row("null-order", "Null host adherents", "Hacking", "✓ Valid", "Faction", json: """{ "name": "null-order" }"""),
                Row("redline", "Couriers and breakers", "Field · security", "✓ Valid", "Faction", json: """{ "name": "redline" }"""),
                Row("ironclad-guild", "Ironclad Systems inner circle", "Hacking · field · security", "✓ Valid", "Faction", json: """{ "name": "ironclad-guild" }"""),
                Row("meridian-cartel", "Meridian Dynamics executives", "Hacking · field · security", "✓ Valid", "Faction", json: """{ "name": "meridian-cartel" }"""),
                Row("test-lab", "Research collective", "Hacking · field · security", "✓ Valid", "Faction", json: """{ "name": "test-lab" }""")
            },
            ["Augmentations"] = new()
            {
                Row("synaptic-bridge", "Hacking skill ×1.08", "$60,000 · 250 reputation", "✓ Valid", "Augmentation", json: """{ "name": "synaptic-bridge", "basePrice": 60000, "effects": { "hackingSkill": 1.08 } }"""),
                Row("neural-overclock", "Hacking speed ×1.05 · chance ×1.10", "$90,000 · 400 reputation", "✓ Valid", "Augmentation", json: """{ "name": "neural-overclock", "basePrice": 90000 }"""),
                Row("cache-optimizer", "Hacking money ×1.10", "$120,000 · 600 reputation", "✓ Valid", "Augmentation", json: """{ "name": "cache-optimizer", "basePrice": 120000 }"""),
                Row("wetware-compiler", "Hacking experience ×1.20", "$150,000 · 800 reputation", "✓ Valid", "Augmentation", json: """{ "name": "wetware-compiler", "basePrice": 150000 }"""),
                Row("packet-sniffer", "Hacking chance ×1.12 · speed ×1.05", "$180,000 · 900 reputation", "✓ Valid", "Augmentation", json: """{ "name": "packet-sniffer", "basePrice": 180000 }""")
            },
            ["Manifest"] = new()
            {
                Row("nullbyte.default", "Content package", "Version 1.0.0 · format 1", "Read-only", "Manifest", json: """{ "formatVersion": 1, "contentId": "nullbyte.default", "contentVersion": "1.0.0" }""")
            },
            ["Events"] = new()
            {
                Row("system.tidelane-first-hack", "server.hack-completed", "run · {targetHostname} {moneyTransferred} {host}", "✕ Error", "Narrative event", validation: "✕ Unknown placeholder {host}", json: """{ "id": "system.tidelane-first-hack", "message": "... {host}" }"""),
                Row("system.root-access", "server.root-access-gained", "run · {hostname}", "✓ Valid", "Narrative event", json: """{ "id": "system.root-access" }"""),
                Row("system.network-discovered", "network.servers-discovered", "run · {hostnames}", "✓ Valid", "Narrative event", json: """{ "id": "system.network-discovered" }""")
            },
            ["Discoveries"] = new()
            {
                Row("market-ledger", "Market ledger", "system.tidelane-first-hack", "✓ Valid", "Discovery", json: """{ "id": "market-ledger" }"""),
                Row("network-map", "Network map", "network.servers-discovered", "✓ Valid", "Discovery", json: """{ "id": "network-map" }""")
            },
            ["Dialogue entries"] = new()
            {
                Row("baseline.greeting", "Baseline", "introductory dialogue", "✓ Valid", "Dialogue entry", json: """{ "id": "baseline.greeting" }""")
            },
            ["Images"] = new()
            {
                Row("system-logo", "System logo", "images/system-logo.png", "✓ Valid", "Image", json: """{ "id": "system-logo" }""")
            }
        };
    }

}

public sealed record CatalogRow(
    string Id, string Primary, string Secondary, string State, string Kind,
    string Money, string Difficulty, string Level, string Ram, string Ports,
    string Connections, string References, string Validation, string JsonPreview)
{
    public bool IsDraft { get; init; }
    public double SortValue { get; init; }
}

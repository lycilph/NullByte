using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace NullByte.ContentEditor.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject
{
    private readonly Dictionary<string, ObservableCollection<CatalogRow>> catalogs = CreateSampleCatalogs();

    public ObservableCollection<CatalogRow> FilteredRows { get; } = [];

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

    public string SelectedRowSubtitle => SelectedRow is null ? string.Empty : $"{SelectedRow.Kind} · {SelectedRow.State}";

    public WorkspaceViewModel() => SelectCategory("Servers");

    partial void OnSearchTextChanged(string value) => RefreshRows();

    partial void OnSelectedRowChanged(CatalogRow? value) => OnPropertyChanged(nameof(SelectedRowSubtitle));

    [RelayCommand]
    private void SelectCategory(string category)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        if (!catalogs.TryGetValue(category, out var rows))
            return;

        SelectedCategory = category;
        SearchText = string.Empty;
        CatalogTitle = category;
        CatalogSubtitle = category switch
        {
            "Servers" or "Connections" => "network.json · representative excerpt",
            "Milestones" or "Capabilities" or "Programs" => "progression.json · representative excerpt",
            "Facilities" or "Courses" or "Companies" or "Crimes" => "activities.json · representative excerpt",
            "Balance settings" => "balance.json · configuration values",
            "Factions" => "factions.json · representative excerpt",
            "Augmentations" => "augmentations.json · representative excerpt",
            "Manifest" => "manifest.json · read-only content metadata",
            _ => "narrative/*.json · representative excerpt"
        };

        RefreshRows();
    }

    private void RefreshRows()
    {
        if (!catalogs.TryGetValue(SelectedCategory, out var rows))
            return;

        var query = SearchText.Trim();
        var filtered = rows.Where(row => string.IsNullOrEmpty(query)
            || row.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Primary.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Secondary.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.State.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();

        FilteredRows.Clear();
        foreach (var row in filtered)
            FilteredRows.Add(row);

        ResultCountText = $"{FilteredRows.Count} items";
        if (SelectedRow is null || !FilteredRows.Contains(SelectedRow))
            SelectedRow = FilteredRows.FirstOrDefault();
    }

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
    string Connections, string References, string Validation, string JsonPreview);

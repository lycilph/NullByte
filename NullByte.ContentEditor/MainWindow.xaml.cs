using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using MahApps.Metro.Controls;

namespace NullByte.ContentEditor;

public partial class MainWindow : MetroWindow
{
    private readonly Dictionary<string, ObservableCollection<CatalogRow>> catalogs;
    private ICollectionView? currentView;

    public MainWindow()
    {
        InitializeComponent();
        catalogs = CreateSampleCatalogs();
        SetCategory("Servers");
        CatalogGrid.SelectedIndex = 0;
    }

    private void Category_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string category })
        {
            SetCategory(category);
        }
    }

    private void SetCategory(string category)
    {
        if (!catalogs.TryGetValue(category, out var rows))
        {
            return;
        }

        CatalogTitle.Text = category;
        CatalogSubtitle.Text = category switch
        {
            "Servers" or "Connections" => "network.json · representative excerpt",
            "Milestones" or "Capabilities" or "Programs" => "progression.json · representative excerpt",
            _ => "narrative/*.json · representative excerpt"
        };

        CatalogGrid.ItemsSource = rows;
        currentView = CollectionViewSource.GetDefaultView(rows);
        currentView.Filter = FilterRow;
        SearchBox.Text = string.Empty;
        UpdateResultCount();
        CatalogGrid.SelectedIndex = rows.Count > 0 ? 0 : -1;
    }

    private bool FilterRow(object item)
    {
        if (item is not CatalogRow row || string.IsNullOrWhiteSpace(SearchBox.Text))
        {
            return true;
        }

        var query = SearchBox.Text.Trim();
        return row.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Primary.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Secondary.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.State.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        currentView?.Refresh();
        UpdateResultCount();
    }

    private void UpdateResultCount()
    {
        ResultCount.Text = currentView is null ? string.Empty : $"{currentView.Cast<object>().Count()} items";
    }

    private void CatalogGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CatalogGrid.SelectedItem is not CatalogRow row)
        {
            return;
        }

        DetailTitle.Text = row.Id;
        DetailSubtitle.Text = $"""{row.Kind} · {row.State}""";
        DetailMoney.Text = row.Money;
        DetailDifficulty.Text = row.Difficulty;
        DetailLevel.Text = row.Level;
        DetailRam.Text = row.Ram;
        DetailPorts.Text = row.Ports;
        DetailConnections.Text = row.Connections;
        DetailReferences.Text = row.References;
        DetailValidation.Text = row.Validation;
        JsonPanel.Text = row.JsonPreview;
    }

    private void DrawerTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tab })
        {
            return;
        }

        ProblemsPanel.Visibility = tab == "Problems" ? Visibility.Visible : Visibility.Collapsed;
        JsonPanel.Visibility = tab == "JSON" ? Visibility.Visible : Visibility.Collapsed;
        OutputPanel.Visibility = tab == "Output" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.K)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Oem2 && !SearchBox.IsKeyboardFocusWithin)
        {
            SearchBox.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.IsKeyboardFocusWithin)
        {
            SearchBox.Clear();
            CatalogGrid.Focus();
            e.Handled = true;
        }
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

    private sealed record CatalogRow(
        string Id, string Primary, string Secondary, string State, string Kind,
        string Money, string Difficulty, string Level, string Ram, string Ports,
        string Connections, string References, string Validation, string JsonPreview);
}

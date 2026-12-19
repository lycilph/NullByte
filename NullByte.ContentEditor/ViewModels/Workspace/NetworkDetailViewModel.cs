using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Content.Network;
using NullByte.ContentEditor.Services.Content;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace NullByte.ContentEditor.ViewModels.Workspace;

/// <summary>Edits the selected network item through the shared in-memory working copy.</summary>
public sealed partial class NetworkDetailViewModel : ObservableObject
{
    private readonly IContentSessionService? session;
    private readonly Action refreshCatalog;
    private readonly Action<string, string> navigate;
    private bool loading;
    private string selectedId = string.Empty;

    public ObservableCollection<string> AvailableServers { get; } = [];
    public ObservableCollection<NetworkPortOptionViewModel> PortOptions { get; } = [];
    public ObservableCollection<CatalogReferenceViewModel> RelatedItems { get; } = [];
    public string RelationshipHeading => IsServerSelected ? "NETWORK CONNECTIONS" : "ENDPOINT SERVERS";
    public bool HasRelatedItems => RelatedItems.Count > 0;
    public string SelectedItemId => selectedId;
    [ObservableProperty] private bool isServerSelected;
    [ObservableProperty] private bool isConnectionSelected;
    [ObservableProperty] private string hostname = string.Empty;
    [ObservableProperty] private string maximumMoney = "0";
    [ObservableProperty] private string startingMoney = "0";
    [ObservableProperty] private string baseDifficulty = "0";
    [ObservableProperty] private string minimumSecurity = "1";
    [ObservableProperty] private string startingSecurity = "1";
    [ObservableProperty] private string requiredHackingLevel = "1";
    [ObservableProperty] private string growthParameter = "0";
    [ObservableProperty] private string maximumRam = "0";
    [ObservableProperty] private string requiredPorts = "0";
    [ObservableProperty] private bool hasRootAccess;
    [ObservableProperty] private bool isHomeServer;
    [ObservableProperty] private string connectionFrom = string.Empty;
    [ObservableProperty] private string connectionTo = string.Empty;
    [ObservableProperty] private string validationMessage = string.Empty;
    [ObservableProperty] private string identityMessage = string.Empty;

    public bool CanClone => IsServerSelected || IsConnectionSelected;
    public string CloneButtonText => IsConnectionSelected ? "Clone connection" : "Clone server";

    public NetworkDetailViewModel(IContentSessionService? session, Action refreshCatalog, Action<string, string>? navigate = null)
    {
        this.session = session;
        this.refreshCatalog = refreshCatalog;
        this.navigate = navigate ?? ((_, _) => { });
    }

    public void Select(CatalogRow? row)
    {
        loading = true;
        try
        {
            IsServerSelected = false;
            IsConnectionSelected = false;
            AvailableServers.Clear();
            RelatedItems.Clear();
            OnPropertyChanged(nameof(HasRelatedItems));
            OnPropertyChanged(nameof(RelationshipHeading));
            if (session?.WorkingCopy.GetFile("network").CurrentDefinition is not NetworkContentDefinition network || row is null)
            {
                ClearFields();
                return;
            }

            foreach (var server in network.Servers.OrderBy(item => item.Hostname, StringComparer.OrdinalIgnoreCase))
                AvailableServers.Add(server.Hostname);

            var serverDefinition = network.Servers.FirstOrDefault(item =>
                row.Kind == "Server" && item.Hostname.Equals(row.Id, StringComparison.OrdinalIgnoreCase));
            if (serverDefinition is not null)
            {
                selectedId = serverDefinition.Hostname;
                IsServerSelected = true;
                OnPropertyChanged(nameof(RelationshipHeading));
                Hostname = serverDefinition.Hostname;
                MaximumMoney = Format(serverDefinition.MaximumMoney);
                StartingMoney = Format(serverDefinition.StartingMoney);
                BaseDifficulty = Format(serverDefinition.BaseDifficulty);
                MinimumSecurity = Format(serverDefinition.MinimumSecurity);
                StartingSecurity = Format(serverDefinition.StartingSecurity);
                RequiredHackingLevel = serverDefinition.RequiredHackingLevel.ToString(CultureInfo.InvariantCulture);
                GrowthParameter = Format(serverDefinition.GrowthParameter);
                MaximumRam = Format(serverDefinition.MaximumRam);
                RequiredPorts = serverDefinition.RequiredPorts.ToString(CultureInfo.InvariantCulture);
                SetPorts(serverDefinition.Ports);
                HasRootAccess = serverDefinition.HasRootAccess;
                IsHomeServer = serverDefinition.IsHomeServer;
                IdentityMessage = $"ID: {serverDefinition.Hostname}";
                ValidationMessage = string.Empty;
                foreach (var edge in network.Connections.Where(edge =>
                    edge.From.Equals(serverDefinition.Hostname, StringComparison.OrdinalIgnoreCase)
                    || edge.To.Equals(serverDefinition.Hostname, StringComparison.OrdinalIgnoreCase)))
                {
                    var direction = edge.From.Equals(serverDefinition.Hostname, StringComparison.OrdinalIgnoreCase) ? "Outbound" : "Inbound";
                    var id = $"{edge.From} → {edge.To}";
                    RelatedItems.Add(new CatalogReferenceViewModel("Connections", id, id, $"{direction} connection", navigate));
                }
                OnPropertyChanged(nameof(HasRelatedItems));
                return;
            }

            var connection = network.Connections.FirstOrDefault(item =>
                row.Kind == "Connection" && $"{item.From} → {item.To}".Equals(row.Id, StringComparison.OrdinalIgnoreCase));
            if (connection is not null)
            {
                selectedId = row.Id;
                IsConnectionSelected = true;
                OnPropertyChanged(nameof(RelationshipHeading));
                ConnectionFrom = connection.From;
                ConnectionTo = connection.To;
                IdentityMessage = $"Connection: {connection.From} → {connection.To}";
                ValidationMessage = string.Empty;
                RelatedItems.Add(new CatalogReferenceViewModel("Servers", connection.From, connection.From, "Source endpoint", navigate));
                RelatedItems.Add(new CatalogReferenceViewModel("Servers", connection.To, connection.To, "Destination endpoint", navigate));
                OnPropertyChanged(nameof(HasRelatedItems));
                return;
            }

            ClearFields();
        }
        finally
        {
            loading = false;
            OnPropertyChanged(nameof(CanClone));
            OnPropertyChanged(nameof(CloneButtonText));
            CloneAsNewCommand.NotifyCanExecuteChanged();
        }
    }

    partial void OnHostnameChanged(string value) => UpdateServer();
    partial void OnMaximumMoneyChanged(string value) => UpdateServer();
    partial void OnStartingMoneyChanged(string value) => UpdateServer();
    partial void OnBaseDifficultyChanged(string value) => UpdateServer();
    partial void OnMinimumSecurityChanged(string value) => UpdateServer();
    partial void OnStartingSecurityChanged(string value) => UpdateServer();
    partial void OnRequiredHackingLevelChanged(string value) => UpdateServer();
    partial void OnGrowthParameterChanged(string value) => UpdateServer();
    partial void OnMaximumRamChanged(string value) => UpdateServer();
    partial void OnRequiredPortsChanged(string value) => UpdateServer();
    partial void OnHasRootAccessChanged(bool value) => UpdateServer();
    partial void OnIsHomeServerChanged(bool value) => UpdateServer();
    partial void OnConnectionFromChanged(string value) => UpdateConnection();
    partial void OnConnectionToChanged(string value) => UpdateConnection();

    [RelayCommand(CanExecute = nameof(CanClone))]
    private void CloneAsNew()
    {
        if (session?.WorkingCopy.GetFile("network").CurrentDefinition is not NetworkContentDefinition network)
            return;

        if (IsServerSelected)
        {
            var source = network.Servers.FirstOrDefault(item => item.Hostname.Equals(selectedId, StringComparison.OrdinalIgnoreCase));
            if (source is null)
                return;
            var baseSlug = Slug(source.Hostname) + "-copy";
            var candidate = baseSlug;
            var suffix = 2;
            while (network.Servers.Any(item => item.Hostname.Equals(candidate, StringComparison.OrdinalIgnoreCase)))
                candidate = $"{baseSlug}-{suffix++}";
            var clone = source with { Hostname = candidate, IsHomeServer = false, HasRootAccess = false };
            selectedId = candidate;
            ReplaceNetwork(network with { Servers = [.. network.Servers, clone] }, candidate);
            return;
        }

        if (IsConnectionSelected)
        {
            var source = network.Connections.FirstOrDefault(item =>
                $"{item.From} → {item.To}".Equals(selectedId, StringComparison.OrdinalIgnoreCase));
            if (source is null)
                return;
            var target = network.Servers.Select(item => item.Hostname)
                .FirstOrDefault(name => !name.Equals(source.From, StringComparison.OrdinalIgnoreCase)
                    && !name.Equals(source.To, StringComparison.OrdinalIgnoreCase)
                    && !network.Connections.Any(edge =>
                        (edge.From.Equals(source.From, StringComparison.OrdinalIgnoreCase) && edge.To.Equals(name, StringComparison.OrdinalIgnoreCase))
                        || (edge.To.Equals(source.From, StringComparison.OrdinalIgnoreCase) && edge.From.Equals(name, StringComparison.OrdinalIgnoreCase))));
            if (target is null)
            {
                ValidationMessage = "No unused server endpoint is available for a connection clone.";
                return;
            }
            var clone = new ConnectionDefinition { From = source.From, To = target };
            selectedId = $"{clone.From} → {clone.To}";
            ReplaceNetwork(network with { Connections = [.. network.Connections, clone] }, selectedId);
        }
    }

    private void UpdateServer()
    {
        if (loading || !IsServerSelected || session?.WorkingCopy.GetFile("network").CurrentDefinition is not NetworkContentDefinition network)
            return;
        if (!TryNumber(MaximumMoney, out var maxMoney)
            || !TryNumber(StartingMoney, out var startMoney)
            || !TryNumber(BaseDifficulty, out var difficulty)
            || !TryNumber(MinimumSecurity, out var minSecurity)
            || !TryNumber(StartingSecurity, out var startSecurity)
            || !TryNumber(GrowthParameter, out var growth)
            || !TryNumber(MaximumRam, out var ram)
            || !int.TryParse(RequiredHackingLevel, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hackingLevel)
            || !int.TryParse(RequiredPorts, NumberStyles.Integer, CultureInfo.InvariantCulture, out var portCount))
        {
            ValidationMessage = "Enter valid numeric values. Changes are applied when all numeric fields are valid.";
            return;
        }
        if (string.IsNullOrWhiteSpace(Hostname))
        {
            ValidationMessage = "Hostname is required.";
            return;
        }
        if (network.Servers.Any(item => !item.Hostname.Equals(selectedId, StringComparison.OrdinalIgnoreCase)
            && item.Hostname.Equals(Hostname.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            ValidationMessage = $"Hostname '{Hostname.Trim()}' is already in use.";
            return;
        }

        var index = IndexOfServer(network, selectedId);
        if (index < 0)
            return;
        var updated = network.Servers[index] with
        {
            Hostname = Hostname.Trim(),
            MaximumMoney = maxMoney,
            StartingMoney = startMoney,
            BaseDifficulty = difficulty,
            MinimumSecurity = minSecurity,
            StartingSecurity = startSecurity,
            RequiredHackingLevel = hackingLevel,
            GrowthParameter = growth,
            MaximumRam = ram,
            RequiredPorts = portCount,
            Ports = PortOptions.Where(option => option.IsSelected).Select(option => option.Name).ToArray(),
            HasRootAccess = HasRootAccess,
            IsHomeServer = IsHomeServer
        };
        var servers = network.Servers.ToArray();
        servers[index] = updated;
        var connections = network.Connections.Select(edge => edge with
        {
            From = edge.From.Equals(selectedId, StringComparison.OrdinalIgnoreCase) ? updated.Hostname : edge.From,
            To = edge.To.Equals(selectedId, StringComparison.OrdinalIgnoreCase) ? updated.Hostname : edge.To
        }).ToArray();
        selectedId = updated.Hostname;
        ReplaceNetwork(network with { Servers = servers, Connections = connections }, selectedId);
        IdentityMessage = $"ID: {selectedId}";
        ValidationMessage = string.Empty;
        RefreshServerChoices();
    }

    private void UpdateConnection()
    {
        if (loading || !IsConnectionSelected || session?.WorkingCopy.GetFile("network").CurrentDefinition is not NetworkContentDefinition network)
            return;
        if (!AvailableServers.Contains(ConnectionFrom) || !AvailableServers.Contains(ConnectionTo))
        {
            ValidationMessage = "Choose both endpoints from the available server list.";
            return;
        }
        if (ConnectionFrom.Equals(ConnectionTo, StringComparison.OrdinalIgnoreCase))
        {
            ValidationMessage = "A connection cannot link a server to itself.";
            return;
        }
        if (network.Connections.Any(edge => !($"{edge.From} → {edge.To}".Equals(selectedId, StringComparison.OrdinalIgnoreCase))
            && ((edge.From.Equals(ConnectionFrom, StringComparison.OrdinalIgnoreCase) && edge.To.Equals(ConnectionTo, StringComparison.OrdinalIgnoreCase))
                || (edge.To.Equals(ConnectionFrom, StringComparison.OrdinalIgnoreCase) && edge.From.Equals(ConnectionTo, StringComparison.OrdinalIgnoreCase)))))
        {
            ValidationMessage = "That connection already exists.";
            return;
        }
        var connections = network.Connections.ToArray();
        var index = Array.FindIndex(connections, edge => $"{edge.From} → {edge.To}".Equals(selectedId, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            return;
        connections[index] = new ConnectionDefinition { From = ConnectionFrom, To = ConnectionTo };
        selectedId = $"{ConnectionFrom} → {ConnectionTo}";
        ReplaceNetwork(network with { Connections = connections }, selectedId);
        IdentityMessage = $"Connection: {selectedId}";
        ValidationMessage = string.Empty;
    }

    private void ReplaceNetwork(NetworkContentDefinition definition, string dirtyId)
    {
        session!.WorkingCopy.GetFile("network").ReplaceDefinition(definition, dirtyId);
        refreshCatalog();
    }

    private void SetPorts(IReadOnlyList<string> selectedPorts)
    {
        PortOptions.Clear();
        foreach (var port in new[] { "ssh", "ftp", "smtp", "http", "sql" })
            PortOptions.Add(new NetworkPortOptionViewModel(port, selectedPorts.Contains(port, StringComparer.OrdinalIgnoreCase), UpdateServer));
    }

    private void RefreshServerChoices()
    {
        if (session?.WorkingCopy.GetFile("network").CurrentDefinition is not NetworkContentDefinition network)
            return;
        AvailableServers.Clear();
        foreach (var server in network.Servers.OrderBy(item => item.Hostname, StringComparer.OrdinalIgnoreCase))
            AvailableServers.Add(server.Hostname);
    }

    private void ClearFields()
    {
        selectedId = string.Empty;
        Hostname = MaximumMoney = StartingMoney = BaseDifficulty = GrowthParameter = MaximumRam = string.Empty;
        PortOptions.Clear();
        MaximumMoney = StartingMoney = "0";
        MinimumSecurity = StartingSecurity = "1";
        RequiredHackingLevel = RequiredPorts = "0";
        ConnectionFrom = ConnectionTo = ValidationMessage = IdentityMessage = string.Empty;
        RelatedItems.Clear();
        OnPropertyChanged(nameof(HasRelatedItems));
        OnPropertyChanged(nameof(RelationshipHeading));
    }

    private static int IndexOfServer(NetworkContentDefinition network, string id) =>
        Array.FindIndex(network.Servers.ToArray(), item => item.Hostname.Equals(id, StringComparison.OrdinalIgnoreCase));
    private static bool TryNumber(string value, out double result) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result);
    private static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Slug(string value)
    {
        var builder = new StringBuilder();
        foreach (var character in value.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
                builder.Append(character);
            else if (builder.Length > 0 && builder[^1] != '-')
                builder.Append('-');
        }
        return builder.ToString().Trim('-');
    }
}

/// <summary>One supported server port and its editable selection state.</summary>
public sealed partial class NetworkPortOptionViewModel(string name, bool isSelected, Action selectionChanged) : ObservableObject
{
    public string Name { get; } = name;

    [ObservableProperty]
    private bool isSelected = isSelected;

    partial void OnIsSelectedChanged(bool value) => selectionChanged();
}

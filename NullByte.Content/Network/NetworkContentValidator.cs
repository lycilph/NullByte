namespace NullByte.Content.Network;

/// <summary>
/// Validates the internal consistency of an authored network definition.
/// </summary>
public sealed class NetworkContentValidator
{
    public IReadOnlyList<NetworkContentValidationError> Validate(NetworkContentDefinition network)
    {
        ArgumentNullException.ThrowIfNull(network);

        List<NetworkContentValidationError> errors = [];
        Dictionary<string, int> serverIndexes = new(StringComparer.OrdinalIgnoreCase);
        var homeServerCount = network.Servers.Count(server => server.IsHomeServer);

        for (var index = 0; index < network.Servers.Count; index++)
        {
            var server = network.Servers[index];
            var path = $"servers[{index}]";

            if (string.IsNullOrWhiteSpace(server.Hostname))
            {
                Add("server.hostname.required", $"{path}.hostname", "Hostname is required.");
            }
            else if (!serverIndexes.TryAdd(server.Hostname.Trim(), index))
            {
                Add("server.hostname.duplicate", $"{path}.hostname", $"Hostname '{server.Hostname}' is not unique.");
            }

            ValidateNonNegative(server.MaximumMoney, $"{path}.maximumMoney");
            ValidateRange(server.StartingMoney, 0, server.MaximumMoney, $"{path}.startingMoney");
            ValidateNonNegative(server.BaseDifficulty, $"{path}.baseDifficulty");
            ValidateNonNegative(server.MinimumSecurity, $"{path}.minimumSecurity");
            ValidateRange(server.StartingSecurity, server.MinimumSecurity, double.MaxValue, $"{path}.startingSecurity");
            ValidateNonNegativeInteger(server.RequiredHackingLevel, $"{path}.requiredHackingLevel");
            ValidateNonNegative(server.GrowthParameter, $"{path}.growthParameter");
            ValidateNonNegative(server.MaximumRam, $"{path}.maximumRam");

            HashSet<string> ports = new(StringComparer.OrdinalIgnoreCase);
            for (var portIndex = 0; portIndex < server.Ports.Count; portIndex++)
            {
                var port = server.Ports[portIndex];
                if (string.IsNullOrWhiteSpace(port))
                {
                    Add("server.port.required", $"{path}.ports[{portIndex}]", "Port identifier is required.");
                }
                else if (!ports.Add(port.Trim()))
                {
                    Add("server.port.duplicate", $"{path}.ports[{portIndex}]", $"Port '{port}' is duplicated.");
                }
            }

            if (server.RequiredPorts < 0 || server.RequiredPorts > server.Ports.Count)
            {
                Add("server.requiredPorts.invalid", $"{path}.requiredPorts",
                    "Required ports must be between zero and the number of exposed ports.");
            }
        }

        if (homeServerCount != 1)
            Add("network.homeServer.count", "servers", "Exactly one server must be marked as the home server.");

        HashSet<string> connections = new(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < network.Connections.Count; index++)
        {
            var connection = network.Connections[index];
            var path = $"connections[{index}]";

            var from = connection.From.Trim();
            var to = connection.To.Trim();

            if (string.IsNullOrWhiteSpace(from) || !serverIndexes.ContainsKey(from))
            {
                Add("connection.from.unknown", $"{path}.from", $"Server '{connection.From}' does not exist.");
            }

            if (string.IsNullOrWhiteSpace(to) || !serverIndexes.ContainsKey(to))
            {
                Add("connection.to.unknown", $"{path}.to", $"Server '{connection.To}' does not exist.");
            }

            if (from.Length > 0 && from.Equals(to, StringComparison.OrdinalIgnoreCase))
            {
                Add("connection.self", path, "A server cannot be connected to itself.");
            }

            if (from.Length > 0 && to.Length > 0)
            {
                var key = string.Compare(from, to, StringComparison.OrdinalIgnoreCase) <= 0
                    ? $"{from}\0{to}"
                    : $"{to}\0{from}";

                if (!connections.Add(key))
                {
                    Add("connection.duplicate", path, "The connection is already defined.");
                }
            }
        }

        return errors;

        void ValidateNonNegative(double value, string path)
        {
            if (!double.IsFinite(value) || value < 0)
            {
                Add("value.nonNegative", path, "Value must be finite and non-negative.");
            }
        }

        void ValidateNonNegativeInteger(int value, string path)
        {
            if (value < 0)
            {
                Add("value.nonNegative", path, "Value must be non-negative.");
            }
        }

        void ValidateRange(double value, double minimum, double maximum, string path)
        {
            if (!double.IsFinite(value) || value < minimum || value > maximum)
            {
                Add("value.range", path, $"Value must be between {minimum} and {maximum}.");
            }
        }

        void Add(string code, string path, string message) =>
            errors.Add(new NetworkContentValidationError(code, path, message));
    }
}

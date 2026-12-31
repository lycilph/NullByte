using System.IO;
using System.Text.Json;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;

public sealed record ChannelScript(IReadOnlyList<string> Handshake, string WorkPrompt);

public static class ChannelContent
{
    public const string DefaultHandshake = "The gatekeeper checks your record.";
    public const string DefaultWorkPrompt = "Work is available. Choose a kind below.";
    private const string ResourceSuffix = "Resources.channels.json";

    public static IReadOnlyDictionary<string, ChannelScript> LoadEmbedded()
    {
        try
        {
            var assembly = typeof(ChannelContent).Assembly;
            var resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(name => name.EndsWith(ResourceSuffix, StringComparison.OrdinalIgnoreCase));
            if (resourceName is null)
                return new Dictionary<string, ChannelScript>(StringComparer.OrdinalIgnoreCase);
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
                return new Dictionary<string, ChannelScript>(StringComparer.OrdinalIgnoreCase);
            using var reader = new StreamReader(stream);
            return Parse(reader.ReadToEnd());
        }
        catch (Exception)
        {
            return new Dictionary<string, ChannelScript>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static IReadOnlyDictionary<string, ChannelScript> Parse(string? json)
    {
        var result = new Dictionary<string, ChannelScript>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json))
            return result;

        try
        {
            var entries = JsonSerializer.Deserialize<Dictionary<string, ChannelEntry?>>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (entries is null)
                return result;

            foreach (var (factionId, entry) in entries)
            {
                if (string.IsNullOrWhiteSpace(factionId) || entry is null)
                    continue;
                var handshake = entry.Handshake?
                    .Where(line => !string.IsNullOrWhiteSpace(line))
                    .Select(line => line.Trim())
                    .ToArray() ?? [];
                var workPrompt = string.IsNullOrWhiteSpace(entry.WorkPrompt) ? string.Empty : entry.WorkPrompt.Trim();
                if (handshake.Length == 0 && workPrompt.Length == 0)
                    continue;
                result[factionId.Trim()] = new ChannelScript(handshake, workPrompt);
            }
        }
        catch (Exception)
        {
            result.Clear();
        }

        return result;
    }

    public static ChannelScript Resolve(IReadOnlyDictionary<string, ChannelScript> scripts, string factionId)
    {
        if (!scripts.TryGetValue(factionId, out var script))
            return new ChannelScript([DefaultHandshake], DefaultWorkPrompt);

        var handshake = script.Handshake.Count > 0 ? script.Handshake : [DefaultHandshake];
        var prompt = string.IsNullOrWhiteSpace(script.WorkPrompt) ? DefaultWorkPrompt : script.WorkPrompt;
        return new ChannelScript(handshake, prompt);
    }

    private sealed record ChannelEntry(string[]? Handshake, string? WorkPrompt);
}

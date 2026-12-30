using System.Text.Json;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public sealed record LectureDefinition(string Title, IReadOnlyList<string> Lines)
{
    public string Text => $"{Title}\n{string.Join('\n', Lines)}";
}

public static class DecryptionStream
{
    private const string Noise = "#$%&@!?;:^~01xZq7Kf9";
    private const double HoldSeconds = 5d;
    private const string GenericText = "encrypted stream";
    private const string ResourceSuffix = "Resources.lectures.json";

    public static string Render(string text, TimeSpan elapsed, double charsPerSecond = 12)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (elapsed < TimeSpan.Zero)
            elapsed = TimeSpan.Zero;

        var rate = charsPerSecond > 0d ? charsPerSecond : 0d;
        var clear = Math.Clamp((int)Math.Min(text.Length, elapsed.TotalSeconds * rate), 0, text.Length);
        var tick = (long)(elapsed.TotalMilliseconds / 250d);
        var result = text.ToCharArray();
        for (var index = clear; index < result.Length; index++)
        {
            if (!char.IsWhiteSpace(result[index]))
                result[index] = Noise[(int)(((long)index * 31 + tick * 17) % Noise.Length)];
        }
        return new string(result);
    }

    public static string RenderCourse(IReadOnlyList<LectureDefinition>? lectures, TimeSpan elapsed, double charsPerSecond = 12)
    {
        if (lectures is null || lectures.Count == 0)
            return Render(GenericText, elapsed, charsPerSecond);

        if (elapsed < TimeSpan.Zero)
            elapsed = TimeSpan.Zero;

        var rate = charsPerSecond > 0d ? charsPerSecond : 0d;
        var durations = new double[lectures.Count];
        var cycleSeconds = 0d;
        for (var index = 0; index < lectures.Count; index++)
        {
            var reveal = rate > 0d ? lectures[index].Text.Length / rate : 0d;
            durations[index] = reveal + HoldSeconds;
            cycleSeconds += durations[index];
        }

        if (cycleSeconds <= 0d)
            return lectures[^1].Text;

        var position = elapsed.TotalSeconds % cycleSeconds;
        for (var index = 0; index < lectures.Count; index++)
        {
            var reveal = durations[index] - HoldSeconds;
            if (position < reveal)
                return Render(lectures[index].Text, TimeSpan.FromSeconds(position), charsPerSecond);
            if (position < durations[index])
                return lectures[index].Text;
            position -= durations[index];
        }

        return lectures[^1].Text;
    }

    public static IReadOnlyDictionary<string, IReadOnlyList<LectureDefinition>> LoadEmbeddedLectures()
    {
        var empty = new Dictionary<string, IReadOnlyList<LectureDefinition>>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var assembly = typeof(DecryptionStream).Assembly;
            var resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(name => name.EndsWith(ResourceSuffix, StringComparison.OrdinalIgnoreCase));
            if (resourceName is null)
                return empty;
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
                return empty;

            var documents = JsonSerializer.Deserialize<Dictionary<string, List<LectureDocument>>>(
                stream,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (documents is null)
                return empty;

            var result = new Dictionary<string, IReadOnlyList<LectureDefinition>>(StringComparer.OrdinalIgnoreCase);
            foreach (var (courseId, entries) in documents)
            {
                if (string.IsNullOrWhiteSpace(courseId) || entries is null || entries.Count == 0)
                    continue;

                var lectures = new List<LectureDefinition>();
                foreach (var entry in entries)
                {
                    if (entry is null || string.IsNullOrWhiteSpace(entry.Title) || entry.Lines is null || entry.Lines.Length == 0)
                        continue;
                    var lines = entry.Lines.Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim()).ToArray();
                    if (lines.Length == 0)
                        continue;
                    lectures.Add(new LectureDefinition(entry.Title.Trim(), lines));
                }

                if (lectures.Count > 0)
                    result[courseId] = lectures;
            }

            return result;
        }
        catch (Exception)
        {
            return empty;
        }
    }

    private sealed record LectureDocument(string Title, string[] Lines);
}

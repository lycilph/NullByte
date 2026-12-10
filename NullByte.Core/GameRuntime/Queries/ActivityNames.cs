namespace NullByte.Core.GameRuntime.Queries;

internal static class ActivityNames
{
    /// <summary>Turns an authored slug such as <c>deal-drugs</c> into a display name such as <c>Deal Drugs</c>.</summary>
    public static string Format(string id) =>
        string.Join(" ", id.Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
}

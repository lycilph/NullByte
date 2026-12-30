namespace NullByte.Presentation.Application.Interface;

public enum InterfaceKind
{
    Classic,
    Enhanced
}

public static class InterfaceKinds
{
    public const string Classic = "classic";
    public const string Enhanced = "enhanced";

    public static string ToPreference(InterfaceKind kind) => kind switch
    {
        InterfaceKind.Classic => Classic,
        InterfaceKind.Enhanced => Enhanced,
        _ => Classic
    };

    public static string ToDisplayName(InterfaceKind kind) => kind switch
    {
        InterfaceKind.Classic => "Classic",
        InterfaceKind.Enhanced => "Enhanced",
        _ => "Classic"
    };

    public static bool TryParse(string? value, out InterfaceKind kind)
    {
        var normalized = value?.Trim();
        if (string.Equals(normalized, Classic, StringComparison.OrdinalIgnoreCase))
        {
            kind = InterfaceKind.Classic;
            return true;
        }
        if (string.Equals(normalized, Enhanced, StringComparison.OrdinalIgnoreCase))
        {
            kind = InterfaceKind.Enhanced;
            return true;
        }

        kind = InterfaceKind.Classic;
        return false;
    }

    public static InterfaceKind ParseOrDefault(string? value) =>
        TryParse(value, out var kind) ? kind : InterfaceKind.Classic;
}

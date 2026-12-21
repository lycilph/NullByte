namespace NullByte.Presentation.Settings;

public enum InterfaceKind
{
    Blue,
    Enhanced
}

public static class InterfaceKinds
{
    public const string Blue = "blue";
    public const string Enhanced = "enhanced";

    public static string ToPreference(InterfaceKind kind) => kind switch
    {
        InterfaceKind.Blue => Blue,
        InterfaceKind.Enhanced => Enhanced,
        _ => Blue
    };

    public static string ToDisplayName(InterfaceKind kind) => kind switch
    {
        InterfaceKind.Blue => "Blue",
        InterfaceKind.Enhanced => "Enhanced",
        _ => "Blue"
    };

    public static bool TryParse(string? value, out InterfaceKind kind)
    {
        if (string.Equals(value?.Trim(), Blue, StringComparison.OrdinalIgnoreCase))
        {
            kind = InterfaceKind.Blue;
            return true;
        }
        if (string.Equals(value?.Trim(), Enhanced, StringComparison.OrdinalIgnoreCase))
        {
            kind = InterfaceKind.Enhanced;
            return true;
        }

        kind = InterfaceKind.Blue;
        return false;
    }

    public static InterfaceKind ParseOrDefault(string? value) =>
        TryParse(value, out var kind) ? kind : InterfaceKind.Blue;
}

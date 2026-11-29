using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

internal static class NetworkMapConstants
{
    public const int BoxHeight = 3;
    public const int Margin = 2;
}

internal static class NetworkMapLabel
{
    public static string Format(string hostname, NetworkServerType type, bool isHome, bool isCurrent)
    {
        var marker = isCurrent ? "@" : isHome ? "#" : " ";
        var typeMarker = type switch
        {
            NetworkServerType.Home => "H",
            NetworkServerType.Cloud => "C",
            _ => "S"
        };
        return $"{marker}[{typeMarker}] {hostname}";
    }
}

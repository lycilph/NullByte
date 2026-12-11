namespace NullByte.Domain.Networking;

/// <summary>Network service ports that can be opened by acquired programs.</summary>
public enum ServerPort
{
    Ssh,
    Ftp,
    Smtp,
    Http,
    Sql
}

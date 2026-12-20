namespace NullByte.ScriptApi;

public sealed class ScriptApiException : Exception
{
    public ScriptApiException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public ScriptApiException(string code, string message, Exception innerException)
        : base(message, innerException)
    {
        Code = code;
    }

    public string Code { get; }
}

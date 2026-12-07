namespace NullByte.Infrastructure.Persistence.Serialization;

/// <summary>
/// Indicates that a save document is malformed, incompatible, or cannot be mapped
/// to the current application save contract.
/// </summary>
public sealed class SaveFormatException : Exception
{
    public SaveFormatException(string message)
        : base(message)
    {
    }

    public SaveFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

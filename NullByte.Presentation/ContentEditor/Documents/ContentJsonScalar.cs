using System.Globalization;
using System.Text.Json;

namespace NullByte.Presentation.ContentEditor.Documents;

public sealed class ContentJsonScalar : ContentJsonNode
{
    private static readonly JsonSerializerOptions StringOptions = new();

    private readonly ContentJsonNodeKind kind;

    private ContentJsonScalar(ContentJsonNodeKind kind, string rawText)
    {
        this.kind = kind;
        RawText = rawText;
    }

    public override ContentJsonNodeKind Kind => kind;

    /// <summary>The exact JSON token text, including quotes for strings.</summary>
    public string RawText { get; }

    public string? StringValue =>
        kind == ContentJsonNodeKind.String
            ? JsonSerializer.Deserialize<string>(RawText)
            : null;

    public bool BooleanValue =>
        kind == ContentJsonNodeKind.Boolean && string.Equals(RawText, "true", StringComparison.Ordinal);

    public static ContentJsonScalar FromString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new ContentJsonScalar(
            ContentJsonNodeKind.String,
            JsonSerializer.Serialize(value, StringOptions));
    }

    internal static ContentJsonScalar FromRawString(string rawText)
    {
        ArgumentException.ThrowIfNullOrEmpty(rawText);
        if (rawText.Length < 2 || rawText[0] != '"' || rawText[^1] != '"')
            throw new ArgumentException("A raw JSON string token must be quoted.", nameof(rawText));
        return new ContentJsonScalar(ContentJsonNodeKind.String, rawText);
    }

    public static ContentJsonScalar FromNumber(string rawText)
    {
        if (string.IsNullOrEmpty(rawText) || !IsValidNumberLiteral(rawText))
            throw new ArgumentException($"'{rawText}' is not a valid JSON number literal.", nameof(rawText));
        return new ContentJsonScalar(ContentJsonNodeKind.Number, rawText);
    }

    public static ContentJsonScalar FromNumber(int value) =>
        new(ContentJsonNodeKind.Number, value.ToString(CultureInfo.InvariantCulture));

    public static ContentJsonScalar FromNumber(long value) =>
        new(ContentJsonNodeKind.Number, value.ToString(CultureInfo.InvariantCulture));

    public static ContentJsonScalar FromNumber(decimal value) =>
        new(ContentJsonNodeKind.Number, value.ToString(CultureInfo.InvariantCulture));

    public static ContentJsonScalar FromNumber(double value)
    {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), "JSON numbers must be finite.");
        return new ContentJsonScalar(ContentJsonNodeKind.Number, value.ToString("R", CultureInfo.InvariantCulture));
    }

    public static ContentJsonScalar FromBoolean(bool value) =>
        new(ContentJsonNodeKind.Boolean, value ? "true" : "false");

    public static ContentJsonScalar CreateNull() =>
        new(ContentJsonNodeKind.Null, "null");

    public static bool IsValidNumberLiteral(string rawText)
    {
        if (string.IsNullOrEmpty(rawText))
            return false;

        var index = 0;
        if (rawText[index] == '-')
            index++;
        if (index >= rawText.Length)
            return false;

        if (rawText[index] == '0')
        {
            index++;
        }
        else if (rawText[index] is >= '1' and <= '9')
        {
            index++;
            while (index < rawText.Length && char.IsAsciiDigit(rawText[index]))
                index++;
        }
        else
        {
            return false;
        }

        if (index < rawText.Length && rawText[index] == '.')
        {
            index++;
            if (index >= rawText.Length || !char.IsAsciiDigit(rawText[index]))
                return false;
            while (index < rawText.Length && char.IsAsciiDigit(rawText[index]))
                index++;
        }

        if (index < rawText.Length && rawText[index] is 'e' or 'E')
        {
            index++;
            if (index < rawText.Length && rawText[index] is '+' or '-')
                index++;
            if (index >= rawText.Length || !char.IsAsciiDigit(rawText[index]))
                return false;
            while (index < rawText.Length && char.IsAsciiDigit(rawText[index]))
                index++;
        }

        return index == rawText.Length;
    }

    public override ContentJsonScalar Clone() => new(kind, RawText);
}

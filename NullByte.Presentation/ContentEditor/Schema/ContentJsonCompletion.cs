using NullByte.Presentation.ContentEditor.Documents;
using System.Text.Json;

namespace NullByte.Presentation.ContentEditor.Schema;

public sealed record ContentCompletionSuggestion(
    string Text,
    string Description,
    int ReplacementStart,
    int ReplacementLength);

public static class ContentJsonCompletionProvider
{
    private enum TokenKind
    {
        OpenObject,
        CloseObject,
        OpenArray,
        CloseArray,
        Colon,
        Comma,
        String,
        Primitive
    }

    private readonly record struct Token(TokenKind Kind, string Text, int Start, int End);

    private sealed class ObjectFrame
    {
        public required ContentJsonSchema Schema { get; init; }
        public required string Path { get; init; }
        public string? PendingKey { get; set; }
        public ContentJsonPropertySchema? PendingProperty { get; set; }
        public HashSet<string> PresentKeys { get; } = new(StringComparer.Ordinal);
        public ObjectState State { get; set; } = ObjectState.ExpectKey;
    }

    private enum ObjectState
    {
        ExpectKey,
        ExpectColon,
        ExpectValue,
        AfterValue
    }

    private sealed class ArrayFrame
    {
        public required string Path { get; init; }
        public ContentJsonSchema? ElementSchema { get; init; }
        public string? OwnerPropertyName { get; init; }
        public int NextIndex { get; set; }
        public bool ExpectValue { get; set; } = true;
        public bool AfterValue { get; set; }
    }

    public static IReadOnlyList<ContentCompletionSuggestion> GetCompletions(
        string text,
        int caretOffset,
        ContentJsonSchema? schema,
        Func<string, IReadOnlyList<string>>? referenceIds = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (schema is null)
            return [];

        var caret = Math.Clamp(caretOffset, 0, text.Length);
        var scan = Scan(text, caret);
        var stack = new List<object>();
        foreach (var token in scan.Tokens)
            ApplyToken(token, schema, stack);

        var insideString = scan.InsideString;
        var stringStart = scan.InsideString ? scan.StringStart : caret;
        var replacementStart = insideString ? stringStart : caret;
        var replacementLength = insideString
            ? (scan.StringClosed ? scan.StringEnd - stringStart + 1 : caret - stringStart)
            : 0;
        var prefix = insideString ? scan.StringPrefix : string.Empty;

        if (stack.Count == 0)
            return [];

        if (stack[^1] is ObjectFrame objectFrame && objectFrame.State == ObjectState.ExpectKey)
            return SuggestProperties(objectFrame, prefix, replacementStart, replacementLength);

        if (stack[^1] is ObjectFrame valueObject && valueObject.State == ObjectState.ExpectValue)
        {
            return SuggestValues(
                valueObject.PendingProperty?.Schema,
                valueObject.PendingKey,
                prefix,
                replacementStart,
                replacementLength,
                referenceIds);
        }

        if (stack[^1] is ArrayFrame arrayFrame && arrayFrame.ExpectValue)
        {
            return SuggestValues(
                arrayFrame.ElementSchema,
                arrayFrame.OwnerPropertyName,
                prefix,
                replacementStart,
                replacementLength,
                referenceIds);
        }

        return [];
    }

    private static IReadOnlyList<ContentCompletionSuggestion> SuggestProperties(
        ObjectFrame frame,
        string prefix,
        int replacementStart,
        int replacementLength)
    {
        var suggestions = new List<ContentCompletionSuggestion>();
        foreach (var property in frame.Schema.Properties)
        {
            if (frame.PresentKeys.Contains(property.Name))
                continue;
            if (prefix.Length > 0 && !property.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;

            suggestions.Add(new ContentCompletionSuggestion(
                JsonSerializer.Serialize(property.Name),
                $"{(property.Required ? "required " : string.Empty)}{Describe(property.Schema)}",
                replacementStart,
                replacementLength));
        }

        return suggestions;
    }

    private static IReadOnlyList<ContentCompletionSuggestion> SuggestValues(
        ContentJsonSchema? schema,
        string? propertyName,
        string prefix,
        int replacementStart,
        int replacementLength,
        Func<string, IReadOnlyList<string>>? referenceIds)
    {
        var values = new List<(string Text, string Description)>();
        if (!string.IsNullOrWhiteSpace(propertyName) && referenceIds is not null)
        {
            foreach (var id in referenceIds(propertyName))
                values.Add((JsonSerializer.Serialize(id), "Content reference"));
        }

        if (schema is { Kind: ContentJsonSchemaKind.Enum })
        {
            foreach (var value in schema.EnumValues)
                values.Add((JsonSerializer.Serialize(value), "Allowed value"));
        }
        else if (schema is { Kind: ContentJsonSchemaKind.Boolean })
        {
            values.Add(("true", "Boolean"));
            values.Add(("false", "Boolean"));
        }

        var suggestions = new List<ContentCompletionSuggestion>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (value, description) in values)
        {
            var unquoted = value.Length >= 2 && value[0] == '"' && value[^1] == '"'
                ? value[1..^1]
                : value;
            if (prefix.Length > 0 &&
                !unquoted.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (!seen.Add(value))
                continue;

            suggestions.Add(new ContentCompletionSuggestion(
                value,
                description,
                replacementStart,
                replacementLength));
        }

        return suggestions;
    }

    private static string Describe(ContentJsonSchema schema) => schema.Kind switch
    {
        ContentJsonSchemaKind.String => "string",
        ContentJsonSchemaKind.Number => "number",
        ContentJsonSchemaKind.Integer => "integer",
        ContentJsonSchemaKind.Boolean => "boolean",
        ContentJsonSchemaKind.Enum => "enum",
        ContentJsonSchemaKind.Array => "array",
        ContentJsonSchemaKind.Object => "object",
        _ => "value"
    };

    private static void ApplyToken(Token token, ContentJsonSchema rootSchema, List<object> stack)
    {
        switch (token.Kind)
        {
            case TokenKind.OpenObject:
                {
                    var schema = ExpectedValueSchema(stack, rootSchema);
                    stack.Add(new ObjectFrame
                    {
                        Schema = schema ?? new ContentJsonSchema { Kind = ContentJsonSchemaKind.Object },
                        Path = ExpectedValuePath(stack)
                    });
                    break;
                }
            case TokenKind.CloseObject:
                if (stack.Count > 0 && stack[^1] is ObjectFrame)
                {
                    stack.RemoveAt(stack.Count - 1);
                    CompleteValue(stack);
                }
                break;
            case TokenKind.OpenArray:
                {
                    var schema = ExpectedValueSchema(stack, rootSchema);
                    stack.Add(new ArrayFrame
                    {
                        Path = ExpectedValuePath(stack),
                        ElementSchema = schema?.ElementSchema,
                        OwnerPropertyName = ExpectedPropertyName(stack)
                    });
                    break;
                }
            case TokenKind.CloseArray:
                if (stack.Count > 0 && stack[^1] is ArrayFrame)
                {
                    stack.RemoveAt(stack.Count - 1);
                    CompleteValue(stack);
                }
                break;
            case TokenKind.Colon:
                if (stack.Count > 0 && stack[^1] is ObjectFrame colonFrame &&
                    colonFrame.State == ObjectState.ExpectColon)
                {
                    colonFrame.State = ObjectState.ExpectValue;
                }
                break;
            case TokenKind.Comma:
                if (stack.Count > 0)
                {
                    switch (stack[^1])
                    {
                        case ObjectFrame commaObject when commaObject.State == ObjectState.AfterValue:
                            commaObject.State = ObjectState.ExpectKey;
                            commaObject.PendingKey = null;
                            commaObject.PendingProperty = null;
                            break;
                        case ArrayFrame commaArray when commaArray.AfterValue:
                            commaArray.ExpectValue = true;
                            commaArray.AfterValue = false;
                            break;
                    }
                }
                break;
            case TokenKind.String:
            case TokenKind.Primitive:
                if (stack.Count == 0)
                    break;
                if (stack[^1] is ObjectFrame frame)
                {
                    if (frame.State == ObjectState.ExpectKey)
                    {
                        frame.PendingKey = token.Text;
                        frame.PendingProperty = frame.Schema.PropertiesByName.GetValueOrDefault(token.Text);
                        frame.PresentKeys.Add(token.Text);
                        frame.State = ObjectState.ExpectColon;
                    }
                    else if (frame.State == ObjectState.ExpectValue)
                    {
                        CompleteValue(stack);
                    }
                }
                else if (stack[^1] is ArrayFrame)
                {
                    CompleteValue(stack);
                }
                break;
        }
    }

    private static void CompleteValue(List<object> stack)
    {
        if (stack.Count == 0)
            return;
        switch (stack[^1])
        {
            case ObjectFrame frame when frame.State == ObjectState.ExpectValue:
                frame.State = ObjectState.AfterValue;
                break;
            case ArrayFrame frame when frame.ExpectValue:
                frame.ExpectValue = false;
                frame.AfterValue = true;
                frame.NextIndex++;
                break;
        }
    }

    private static ContentJsonSchema? ExpectedValueSchema(List<object> stack, ContentJsonSchema rootSchema)
    {
        if (stack.Count == 0)
            return rootSchema;
        return stack[^1] switch
        {
            ObjectFrame frame when frame.State == ObjectState.ExpectValue =>
                frame.PendingProperty?.Schema,
            ArrayFrame frame when frame.ExpectValue =>
                frame.ElementSchema,
            _ => null
        };
    }

    private static string ExpectedValuePath(List<object> stack)
    {
        if (stack.Count == 0)
            return string.Empty;
        return stack[^1] switch
        {
            ObjectFrame frame when frame.State == ObjectState.ExpectValue =>
                ContentJsonPath.Property(frame.Path, frame.PendingKey ?? string.Empty),
            ArrayFrame frame =>
                ContentJsonPath.Index(frame.Path, frame.NextIndex),
            _ => string.Empty
        };
    }

    private static string? ExpectedPropertyName(List<object> stack) =>
        stack.Count > 0 && stack[^1] is ObjectFrame frame
            ? frame.PendingKey
            : stack.Count > 0 && stack[^1] is ArrayFrame array
                ? array.OwnerPropertyName
                : null;

    private readonly record struct ScanResult(
        List<Token> Tokens,
        bool InsideString,
        int StringStart,
        int StringEnd,
        bool StringClosed,
        string StringPrefix);

    private static ScanResult Scan(string text, int caret)
    {
        var tokens = new List<Token>();
        var index = 0;
        while (index < caret)
        {
            var current = text[index];
            if (char.IsWhiteSpace(current))
            {
                index++;
                continue;
            }

            if (current == '/' && index + 1 < text.Length)
            {
                if (text[index + 1] == '/')
                {
                    index += 2;
                    while (index < caret && text[index] is not ('\r' or '\n'))
                        index++;
                    continue;
                }
                if (text[index + 1] == '*')
                {
                    index += 2;
                    while (index + 1 < text.Length && !(text[index] == '*' && text[index + 1] == '/'))
                        index++;
                    index = Math.Min(text.Length, index + 2);
                    continue;
                }
            }

            switch (current)
            {
                case '{':
                    tokens.Add(new Token(TokenKind.OpenObject, "{", index, index + 1));
                    index++;
                    continue;
                case '}':
                    tokens.Add(new Token(TokenKind.CloseObject, "}", index, index + 1));
                    index++;
                    continue;
                case '[':
                    tokens.Add(new Token(TokenKind.OpenArray, "[", index, index + 1));
                    index++;
                    continue;
                case ']':
                    tokens.Add(new Token(TokenKind.CloseArray, "]", index, index + 1));
                    index++;
                    continue;
                case ':':
                    tokens.Add(new Token(TokenKind.Colon, ":", index, index + 1));
                    index++;
                    continue;
                case ',':
                    tokens.Add(new Token(TokenKind.Comma, ",", index, index + 1));
                    index++;
                    continue;
                case '"':
                    {
                        var start = index;
                        var end = FindStringEnd(text, start);
                        var closed = end >= 0;
                        var tokenEnd = closed ? end + 1 : text.Length;
                        if (!closed || end >= caret)
                        {
                            var prefix = text[(start + 1)..Math.Clamp(caret, start + 1, text.Length)];
                            return new ScanResult(
                                tokens,
                                InsideString: true,
                                StringStart: start,
                                StringEnd: closed ? end : -1,
                                StringClosed: closed,
                                StringPrefix: prefix);
                        }

                        var raw = text[start..tokenEnd];
                        var decoded = TryDeserializeString(raw) ?? text[(start + 1)..end];
                        tokens.Add(new Token(TokenKind.String, decoded, start, tokenEnd));
                        index = tokenEnd;
                        continue;
                    }
                default:
                    {
                        var start = index;
                        while (index < caret &&
                               !char.IsWhiteSpace(text[index]) &&
                               text[index] is not ('{' or '}' or '[' or ']' or ':' or ',' or '"'))
                        {
                            index++;
                        }
                        if (index == start)
                            index++;
                        tokens.Add(new Token(TokenKind.Primitive, text[start..index], start, index));
                        continue;
                    }
            }
        }

        return new ScanResult(tokens, false, -1, -1, false, string.Empty);
    }

    private static int FindStringEnd(string text, int start)
    {
        var escaped = false;
        for (var index = start + 1; index < text.Length; index++)
        {
            var current = text[index];
            if (current is '\r' or '\n')
                return -1;
            if (escaped)
            {
                escaped = false;
                continue;
            }
            if (current == '\\')
            {
                escaped = true;
                continue;
            }
            if (current == '"')
            {
                var next = index + 1;
                while (next < text.Length && text[next] is ' ' or '\t' or '\r' or '\n')
                    next++;
                if (next >= text.Length || text[next] is ':' or ',' or '}' or ']' or '/')
                    return index;
                return -1;
            }
        }
        return -1;
    }

    private static string? TryDeserializeString(string raw)
    {
        try
        {
            return JsonSerializer.Deserialize<string>(raw);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

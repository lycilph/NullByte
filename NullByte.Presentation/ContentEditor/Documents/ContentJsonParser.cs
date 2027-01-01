using System.Text.Json;

namespace NullByte.Presentation.ContentEditor.Documents;

internal static class ContentJsonParser
{
    public static ContentJsonDocument Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return new Parser(json).ParseDocument();
    }

    private sealed class Parser
    {
        private readonly string text;
        private int index;
        private int line = 1;
        private int column = 1;

        public Parser(string text)
        {
            this.text = text;
            if (text.Length > 0 && text[0] == '\uFEFF')
                index = 1;
        }

        public ContentJsonDocument ParseDocument()
        {
            var leading = ReadTrivia(string.Empty);
            if (index >= text.Length)
                throw Error("Expected a JSON value.", string.Empty, line, column);

            var root = ParseValue(string.Empty);
            var trailing = ReadTrivia(string.Empty);
            if (index < text.Length)
                throw Error("Unexpected content after the JSON value.", string.Empty, line, column);

            return new ContentJsonDocument(root, leading, trailing);
        }

        private ContentJsonNode ParseValue(string path)
        {
            if (index >= text.Length)
                throw Error("Expected a JSON value.", path, line, column);

            var startLine = line;
            var startColumn = column;
            ContentJsonNode node = text[index] switch
            {
                '{' => ParseObject(path),
                '[' => ParseArray(path),
                '"' => ParseStringValue(path),
                't' => ParseLiteral("true", ContentJsonScalar.FromBoolean(true), path),
                'f' => ParseLiteral("false", ContentJsonScalar.FromBoolean(false), path),
                'n' => ParseLiteral("null", ContentJsonScalar.CreateNull(), path),
                '-' or >= '0' and <= '9' => ParseNumber(path),
                _ => throw Error($"Unexpected character '{text[index]}'.", path, line, column)
            };
            node.Line = startLine;
            node.Column = startColumn;
            return node;
        }

        private ContentJsonScalar ParseStringValue(string path)
        {
            var token = ParseStringToken(path);
            return ContentJsonScalar.FromRawString(token.Raw);
        }

        private ContentJsonObject ParseObject(string path)
        {
            Expect('{', path);
            var result = new ContentJsonObject();
            var pendingComments = ReadTrivia(path);
            if (TryConsume('}'))
            {
                result.TrailingComments = pendingComments;
                return result;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            while (true)
            {
                if (index >= text.Length)
                    throw Error("Unterminated object.", path, line, column);
                if (text[index] != '"')
                    throw Error("Expected a property name.", path, line, column);

                var nameToken = ParseStringToken(path);
                var namePath = ContentJsonPath.Property(path, nameToken.Decoded);
                if (!seen.Add(nameToken.Decoded))
                    throw Error($"Duplicate property '{nameToken.Decoded}'.", namePath, nameToken.Line, nameToken.Column);

                var comments = new List<string>(pendingComments);
                comments.AddRange(ReadTrivia(namePath));
                Expect(':', namePath);
                comments.AddRange(ReadTrivia(namePath));

                var value = ParseValue(namePath);
                var parsedProperty = new ContentJsonProperty(nameToken.Decoded, value, nameToken.Raw, comments)
                {
                    Line = nameToken.Line,
                    Column = nameToken.Column
                };
                result.Insert(result.Properties.Count, parsedProperty);

                pendingComments = ReadTrivia(namePath);
                if (TryConsume(','))
                {
                    pendingComments.AddRange(ReadTrivia(path));
                    continue;
                }
                if (TryConsume('}'))
                {
                    result.TrailingComments = pendingComments;
                    return result;
                }

                throw Error("Expected ',' or '}'.", path, line, column);
            }
        }

        private ContentJsonArray ParseArray(string path)
        {
            Expect('[', path);
            var result = new ContentJsonArray();
            var pendingComments = ReadTrivia(path);
            if (TryConsume(']'))
            {
                result.TrailingComments = pendingComments;
                return result;
            }

            while (true)
            {
                if (index >= text.Length)
                    throw Error("Unterminated array.", path, line, column);

                var itemPath = ContentJsonPath.Index(path, result.Items.Count);
                var value = ParseValue(itemPath);
                var parsedItem = new ContentJsonArrayItem(value, pendingComments)
                {
                    Line = value.Line,
                    Column = value.Column
                };
                result.Insert(result.Items.Count, parsedItem);

                pendingComments = ReadTrivia(path);
                if (TryConsume(','))
                {
                    pendingComments.AddRange(ReadTrivia(path));
                    continue;
                }
                if (TryConsume(']'))
                {
                    result.TrailingComments = pendingComments;
                    return result;
                }

                throw Error("Expected ',' or ']'.", path, line, column);
            }
        }

        private ContentJsonScalar ParseLiteral(string literal, ContentJsonScalar scalar, string path)
        {
            var startLine = line;
            var startColumn = column;
            if (index + literal.Length > text.Length ||
                !string.Equals(text.AsSpan(index, literal.Length).ToString(), literal, StringComparison.Ordinal))
            {
                throw Error($"Invalid literal. Expected '{literal}'.", path, startLine, startColumn);
            }

            for (var i = 0; i < literal.Length; i++)
                Advance();
            return scalar;
        }

        private ContentJsonScalar ParseNumber(string path)
        {
            var start = index;
            var startLine = line;
            var startColumn = column;

            if (text[index] == '-')
                Advance();
            if (index >= text.Length)
                throw Error("Invalid number.", path, startLine, startColumn);

            if (text[index] == '0')
            {
                Advance();
            }
            else if (text[index] is >= '1' and <= '9')
            {
                Advance();
                while (index < text.Length && char.IsAsciiDigit(text[index]))
                    Advance();
            }
            else
            {
                throw Error("Invalid number.", path, startLine, startColumn);
            }

            if (index < text.Length && text[index] == '.')
            {
                Advance();
                if (index >= text.Length || !char.IsAsciiDigit(text[index]))
                    throw Error("Invalid number.", path, startLine, startColumn);
                while (index < text.Length && char.IsAsciiDigit(text[index]))
                    Advance();
            }

            if (index < text.Length && text[index] is 'e' or 'E')
            {
                Advance();
                if (index < text.Length && text[index] is '+' or '-')
                    Advance();
                if (index >= text.Length || !char.IsAsciiDigit(text[index]))
                    throw Error("Invalid number.", path, startLine, startColumn);
                while (index < text.Length && char.IsAsciiDigit(text[index]))
                    Advance();
            }

            var raw = text[start..index];
            if (!ContentJsonScalar.IsValidNumberLiteral(raw))
                throw Error("Invalid number.", path, startLine, startColumn);
            return ContentJsonScalar.FromNumber(raw);
        }

        private (string Raw, string Decoded, int Line, int Column) ParseStringToken(string path)
        {
            if (index >= text.Length || text[index] != '"')
                throw Error("Expected a string.", path, line, column);

            var start = index;
            var startLine = line;
            var startColumn = column;
            Advance();

            while (index < text.Length)
            {
                var current = text[index];
                if (current == '"')
                {
                    Advance();
                    var raw = text[start..index];
                    try
                    {
                        var decoded = JsonSerializer.Deserialize<string>(raw) ?? string.Empty;
                        return (raw, decoded, startLine, startColumn);
                    }
                    catch (JsonException exception)
                    {
                        throw Error($"Invalid string literal: {exception.Message}", path, startLine, startColumn);
                    }
                }

                if (current < 0x20)
                    throw Error("Unescaped control character in string.", path, line, column);

                if (current == '\\')
                {
                    Advance();
                    if (index >= text.Length)
                        break;
                    Advance();
                    continue;
                }

                Advance();
            }

            throw Error("Unterminated string.", path, startLine, startColumn);
        }

        private List<string> ReadTrivia(string path)
        {
            var comments = new List<string>();
            while (index < text.Length)
            {
                var current = text[index];
                if (current is ' ' or '\t' or '\r' or '\n')
                {
                    Advance();
                    continue;
                }

                if (current == '/' && Peek() == '/')
                {
                    var start = index;
                    var startLine = line;
                    var startColumn = column;
                    Advance();
                    Advance();
                    while (index < text.Length && text[index] is not ('\r' or '\n'))
                        Advance();
                    comments.Add(text[start..index]);
                    continue;
                }

                if (current == '/' && Peek() == '*')
                {
                    var start = index;
                    var startLine = line;
                    var startColumn = column;
                    Advance();
                    Advance();
                    while (true)
                    {
                        if (index >= text.Length)
                            throw Error("Unterminated block comment.", path, startLine, startColumn);
                        if (text[index] == '*' && Peek() == '/')
                        {
                            Advance();
                            Advance();
                            break;
                        }
                        Advance();
                    }
                    comments.Add(text[start..index]);
                    continue;
                }

                if (current == '/')
                    throw Error("Unexpected character '/'.", path, line, column);
                break;
            }

            return comments;
        }

        private void Expect(char expected, string path)
        {
            if (index >= text.Length || text[index] != expected)
                throw Error($"Expected '{expected}'.", path, line, column);
            Advance();
        }

        private bool TryConsume(char expected)
        {
            if (index >= text.Length || text[index] != expected)
                return false;
            Advance();
            return true;
        }

        private char Peek() => index + 1 < text.Length ? text[index + 1] : '\0';

        private void Advance()
        {
            if (index >= text.Length)
                return;

            var current = text[index++];
            if (current == '\r')
            {
                if (index < text.Length && text[index] == '\n')
                    index++;
                line++;
                column = 1;
            }
            else if (current == '\n')
            {
                line++;
                column = 1;
            }
            else
            {
                column++;
            }
        }

        private static ContentJsonParseException Error(string message, string path, int line, int column) =>
            new($"{message} (line {line}, column {column}, path '{path}').", path, line, column);
    }
}

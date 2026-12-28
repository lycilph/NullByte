using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text;

namespace NullByte.Scripting.Compilation;

/// <summary>
/// Wraps player-authored top-level C# source in the same generated entry point
/// used by the script compiler, while retaining mappings between generated and
/// player-buffer offsets for editor language-service results.
/// </summary>
internal static class ScriptSourceGenerator
{
    internal readonly record struct SourceSegment(int OriginalStart, int Length, int GeneratedStart);

    internal sealed record GeneratedScript(string Text, IReadOnlyList<SourceSegment> Segments)
    {
        public int ToGenerated(int originalOffset)
        {
            foreach (var segment in Segments)
            {
                if (originalOffset >= segment.OriginalStart
                    && originalOffset < segment.OriginalStart + segment.Length)
                    return segment.GeneratedStart + originalOffset - segment.OriginalStart;
            }

            if (Segments.Count == 0)
                return Text.Length;

            var last = Segments[^1];
            return last.GeneratedStart + last.Length;
        }

        public bool TryMapGeneratedSpan(TextSpan generatedSpan, out TextSpan originalSpan)
        {
            foreach (var segment in Segments)
            {
                var generatedEnd = segment.GeneratedStart + segment.Length;
                if (generatedSpan.Start >= segment.GeneratedStart && generatedSpan.End <= generatedEnd)
                {
                    var start = segment.OriginalStart + generatedSpan.Start - segment.GeneratedStart;
                    originalSpan = new TextSpan(start, generatedSpan.Length);
                    return true;
                }
            }

            originalSpan = default;
            return false;
        }

        public bool TryMapGeneratedPosition(int generatedPosition, out int originalPosition)
        {
            foreach (var segment in Segments)
            {
                var generatedEnd = segment.GeneratedStart + segment.Length;
                if (generatedPosition >= segment.GeneratedStart && generatedPosition <= generatedEnd)
                {
                    originalPosition = segment.OriginalStart + generatedPosition - segment.GeneratedStart;
                    return true;
                }
            }

            originalPosition = 0;
            return false;
        }
    }

    public static GeneratedScript GenerateMapped(SourceText source, CompilationUnitSyntax root, string fileName)
    {
        var headerEnd = root.Usings.Count > 0 ? root.Usings[^1].FullSpan.End : 0;
        var firstDeclaration = root.Members.FirstOrDefault(member => member is not GlobalStatementSyntax);
        var bodyEnd = firstDeclaration?.FullSpan.Start ?? source.Length;
        bodyEnd = Math.Clamp(bodyEnd, headerEnd, source.Length);

        var header = source.ToString(TextSpan.FromBounds(0, headerEnd));
        var body = source.ToString(TextSpan.FromBounds(headerEnd, bodyEnd));
        var declarations = source.ToString(TextSpan.FromBounds(bodyEnd, source.Length));
        var escapedFileName = fileName.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);

        var builder = new StringBuilder();
        var segments = new List<SourceSegment>();

        AddSegment(0, headerEnd, header);
        AppendLine(builder, "#pragma warning disable CS0105 // player scripts commonly include these usings");
        AppendLine(builder, "using System;");
        AppendLine(builder, "using System.Collections.Generic;");
        AppendLine(builder, "using System.Linq;");
        AppendLine(builder, "using System.Threading;");
        AppendLine(builder, "using System.Threading.Tasks;");
        AppendLine(builder, "using NullByte.ScriptApi;");
        AppendLine(builder, "#pragma warning restore CS0105");
        AppendLine(builder, "#pragma warning disable CS1998 // scripts do not have to await anything");
        AppendLine(builder, "#line hidden");
        AppendLine(builder, $"public sealed class {ScriptCompiler.ScriptTypeName}");
        AppendLine(builder, "{");
        AppendLine(builder, "    public async Task Run(IScriptApi nb, string[] args)");
        AppendLine(builder, "    {");
        AppendLine(builder, $"#line {LineOf(source, headerEnd)} \"{escapedFileName}\"");

        AddSegment(headerEnd, bodyEnd - headerEnd, body);

        AppendLine(builder, "#line hidden");
        AppendLine(builder, "    }");
        AppendLine(builder, "}");
        AppendLine(builder, "#pragma warning restore CS1998");

        if (declarations.Length > 0)
        {
            AppendLine(builder, $"#line {LineOf(source, bodyEnd)} \"{escapedFileName}\"");
            AddSegment(bodyEnd, source.Length - bodyEnd, declarations);
        }

        return new GeneratedScript(builder.ToString(), segments);

        void AddSegment(int originalStart, int length, string text)
        {
            if (length == 0)
                return;
            segments.Add(new SourceSegment(originalStart, length, builder.Length));
            builder.Append(text);
            if (text.Length == 0 || text[^1] is not ('\n' or '\r'))
                builder.AppendLine();
        }
    }

    private static int LineOf(SourceText source, int position)
        => source.Lines.GetLineFromPosition(Math.Min(position, source.Length)).LineNumber + 1;

    private static void AppendLine(StringBuilder builder, string text) => builder.AppendLine(text);
}

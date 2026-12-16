using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.QuickInfo;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NullByte.Core.Scripting;

namespace NullByte.Scripting.LanguageService;

public sealed partial class ScriptLanguageService
{
    public async Task<ScriptHoverResult?> GetHoverAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        var offset = Math.Clamp(request.CaretOffset, 0, request.SourceText.Length);
        var prepared = await PrepareAsync(request, offset, cancellationToken).ConfigureAwait(false);
        var symbol = await SymbolFinder.FindSymbolAtPositionAsync(
            prepared.Document, prepared.GeneratedPosition, cancellationToken).ConfigureAwait(false);
        if (symbol is null)
            return null;

        var quickInfoService = QuickInfoService.GetService(prepared.Document);
        var item = quickInfoService is null
            ? null
            : await quickInfoService.GetQuickInfoAsync(
                prepared.Document, prepared.GeneratedPosition, cancellationToken).ConfigureAwait(false);
        var signature = item is null
            ? string.Empty
            : SectionText(item, QuickInfoSectionKinds.Description);
        if (signature.Length == 0)
            signature = symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

        var documentation = item is null
            ? null
            : SectionText(item, QuickInfoSectionKinds.DocumentationComments);
        if (string.IsNullOrWhiteSpace(documentation))
            documentation = Flatten(DocumentationRoot(symbol)?.Element("summary"));
        var ramCost = symbol is IMethodSymbol method && TryGetRamCost(method, out var cost)
            ? cost
            : (double?)null;
        return new ScriptHoverResult(signature, documentation, ramCost);
    }

    public async Task<ScriptDefinitionResult?> GetDefinitionAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        var offset = Math.Clamp(request.CaretOffset, 0, request.SourceText.Length);
        var prepared = await PrepareAsync(request, offset, cancellationToken).ConfigureAwait(false);
        var symbol = await SymbolFinder.FindSymbolAtPositionAsync(
            prepared.Document, prepared.GeneratedPosition, cancellationToken).ConfigureAwait(false);
        var location = symbol?.Locations.FirstOrDefault(candidate => candidate.IsInSource);
        if (location?.SourceTree is not { } tree)
            return null;

        var mapped = location.GetMappedLineSpan();
        if (!mapped.IsValid)
            return null;
        var line = mapped.StartLinePosition.Line + 1;
        var column = mapped.StartLinePosition.Character + 1;
        if (tree == await prepared.Document.GetSyntaxTreeAsync(cancellationToken))
            return new ScriptDefinitionResult(null, line, column);

        var path = string.IsNullOrWhiteSpace(mapped.Path) ? tree.FilePath : mapped.Path;
        return string.IsNullOrWhiteSpace(path)
            ? null
            : new ScriptDefinitionResult(path, line, column);
    }

    public async Task<ScriptSignatureHelp?> GetSignatureHelpAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        var offset = Math.Clamp(request.CaretOffset, 0, request.SourceText.Length);
        var prepared = await PrepareAsync(request, offset, cancellationToken).ConfigureAwait(false);
        var root = await prepared.Document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var model = await prepared.Document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || model is null)
            return null;

        var token = root.FindToken(Math.Max(prepared.GeneratedPosition - 1, 0));
        var argumentList = token.Parent?.AncestorsAndSelf().OfType<ArgumentListSyntax>()
            .FirstOrDefault(arguments =>
                (arguments.Parent is InvocationExpressionSyntax or ObjectCreationExpressionSyntax)
                && prepared.GeneratedPosition >= arguments.OpenParenToken.Span.End
                && (arguments.CloseParenToken.IsMissing || prepared.GeneratedPosition <= arguments.CloseParenToken.SpanStart));
        if (argumentList?.Parent is not { } call)
            return null;

        IEnumerable<IMethodSymbol> methods = call switch
        {
            InvocationExpressionSyntax invocation => GetInvocationCandidates(model, invocation, cancellationToken),
            ObjectCreationExpressionSyntax creation when model.GetTypeInfo(creation, cancellationToken).Type is INamedTypeSymbol type
                => type.InstanceConstructors,
            _ => [],
        };
        var candidates = methods
            .Where(method => model.IsAccessible(prepared.GeneratedPosition, method))
            .Distinct<IMethodSymbol>(SymbolEqualityComparer.Default)
            .OrderBy(method => method.Parameters.Length)
            .ToArray();
        if (candidates.Length == 0)
            return null;

        var argumentIndex = argumentList.Arguments.GetSeparators()
            .Count(separator => separator.Span.End <= prepared.GeneratedPosition);
        var resolved = model.GetSymbolInfo(call, cancellationToken).Symbol as IMethodSymbol;
        var active = Array.FindIndex(candidates, method =>
            resolved is not null && SymbolEqualityComparer.Default.Equals(method, resolved));
        if (active < 0)
            active = Array.FindIndex(candidates, method => method.Parameters.Length > argumentIndex
                || (method.Parameters.Length > 0 && method.Parameters[^1].IsParams));
        if (active < 0)
            active = 0;

        return new ScriptSignatureHelp(
            candidates.Select(method => ToSignature(method, argumentList, argumentIndex)).ToArray(),
            active);
    }

    private static IEnumerable<IMethodSymbol> GetInvocationCandidates(
        SemanticModel model,
        InvocationExpressionSyntax invocation,
        CancellationToken cancellationToken)
    {
        var group = model.GetMemberGroup(invocation.Expression, cancellationToken)
            .OfType<IMethodSymbol>()
            .ToArray();
        if (group.Length > 0)
            return group;

        var info = model.GetSymbolInfo(invocation, cancellationToken);
        return info.Symbol is IMethodSymbol method
            ? [method]
            : info.CandidateSymbols.OfType<IMethodSymbol>();
    }

    private static ScriptSignature ToSignature(
        IMethodSymbol method,
        ArgumentListSyntax arguments,
        int argumentIndex)
    {
        var documentation = DocumentationRoot((method.ReducedFrom ?? method).OriginalDefinition);
        var parameters = method.Parameters.Select(parameter => new ScriptParameterHelp(
            parameter.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            Flatten(documentation?.Elements("param")
                .FirstOrDefault(element => (string?)element.Attribute("name") == parameter.Name))))
            .ToArray();
        var constructor = method.MethodKind == MethodKind.Constructor;
        var name = constructor
            ? method.ContainingType.Name
            : method.Name + (method.TypeParameters.Length == 0 ? string.Empty
                : $"<{string.Join(", ", method.TypeParameters.Select(type => type.Name))}>");
        var returnType = constructor ? string.Empty
            : method.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + " ";
        var namedArgument = arguments.Arguments.ElementAtOrDefault(argumentIndex)?.NameColon?.Name.Identifier.ValueText;
        var activeParameter = namedArgument is null
            ? Math.Min(argumentIndex, Math.Max(0, parameters.Length - 1))
            : Math.Max(0, Array.FindIndex(method.Parameters.ToArray(), parameter => parameter.Name == namedArgument));
        var ramCost = TryGetRamCost(method, out var cost) ? cost : (double?)null;
        return new ScriptSignature(
            $"{returnType}{name}({string.Join(", ", parameters.Select(parameter => parameter.Label))})",
            Flatten(documentation?.Element("summary")),
            ramCost,
            activeParameter,
            parameters);
    }

    private static string SectionText(QuickInfoItem item, string kind) =>
        string.Concat(item.Sections.Where(section => section.Kind == kind)
            .SelectMany(section => section.TaggedParts).Select(part => part.Text)).Trim();

    private static XElement? DocumentationRoot(ISymbol symbol)
    {
        var xml = symbol.GetDocumentationCommentXml();
        if (string.IsNullOrWhiteSpace(xml))
            return null;
        try { return XDocument.Parse(xml).Root; }
        catch (XmlException) { return null; }
    }

    private static string? Flatten(XElement? element)
    {
        if (element is null)
            return null;
        foreach (var reference in element.Descendants()
            .Where(child => child.Name == "see" || child.Name == "paramref").ToList())
        {
            var name = reference.Attribute("cref")?.Value.Split('.').Last()
                ?? reference.Attribute("name")?.Value
                ?? reference.Attribute("langword")?.Value
                ?? string.Empty;
            reference.ReplaceWith(name);
        }
        var text = Regex.Replace(element.Value, @"\s+", " ").Trim();
        return text.Length == 0 ? null : text;
    }

    private static bool TryGetRamCost(IMethodSymbol method, out double cost)
    {
        foreach (var attribute in method.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == "NullByte.ScriptApi.RamCostAttribute"
                && attribute.ConstructorArguments is [{ Value: double value }])
            {
                cost = value;
                return true;
            }
        }
        cost = 0;
        return false;
    }
}

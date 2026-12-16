using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Compilation;

/// <summary>
/// Computes a script's static RAM cost: a base cost plus the
/// <see cref="RamCostAttribute"/> cost of every distinct ScriptApi method or
/// property used anywhere in the analyzed trees. Both invocations and
/// method-group references (for example aliasing <c>nb.Server.HackAsync</c> into a
/// delegate, then calling the delegate) count, and overloads of one API
/// function count once (keyed by containing type + member name).
/// </summary>
/// <summary>One component of a script's static RAM cost (base cost or one distinct API method).</summary>
internal sealed record RamCostComponent(string Label, double CostGb);

internal static class ScriptRamAnalyzer
{
    public const double BaseCost = 1.6;

    public static (double Total, IReadOnlyList<RamCostComponent> Breakdown) CalculateWithBreakdown(
        CSharpCompilation compilation, IEnumerable<SyntaxTree> trees)
    {
        var ramCostAttribute = compilation.GetTypeByMetadataName(typeof(RamCostAttribute).FullName!);
        var counted = new HashSet<string>(StringComparer.Ordinal);
        var components = new List<RamCostComponent> { new("Base script cost", BaseCost) };

        foreach (var tree in trees)
        {
            var semanticModel = compilation.GetSemanticModel(tree);

            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (node is not (InvocationExpressionSyntax or IdentifierNameSyntax or MemberAccessExpressionSyntax))
                    continue;

                ISymbol? symbol = semanticModel.GetSymbolInfo(node).Symbol;
                if (symbol is not (IMethodSymbol or IPropertySymbol))
                    continue;

                if (!symbol.GetAttributes().Any(attribute =>
                        SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, ramCostAttribute)))
                    continue;

                var key = $"{symbol.ContainingType?.ToDisplayString()}::{symbol.Name}";
                if (counted.Add(key))
                    components.Add(new RamCostComponent(LabelFor(symbol), GetRamCost(symbol)));
            }
        }

        return (components.Sum(component => component.CostGb), components);
    }

    private static string LabelFor(ISymbol symbol)
    {
        var containing = symbol.ContainingType?.Name;
        if (containing is null or "IScriptApi")
            return $"{symbol.Name}()";

        if (containing is "IScriptServerApi" or "IScriptNetworkApi" or "IScriptProcessApi")
            return $"{containing.Substring("IScript".Length, containing.Length - "IScript".Length - "Api".Length)}.{symbol.Name}()";

        return $"{containing}.{symbol.Name}()";
    }

    private static double GetRamCost(ISymbol method)
    {
        var attribute = method.GetAttributes()
            .First(attribute =>
                attribute.AttributeClass?.ToDisplayString() == typeof(RamCostAttribute).FullName);

        if (attribute.ConstructorArguments.Length != 1)
            throw new InvalidOperationException($"Invalid RamCost attribute on {method.ToDisplayString()}.");

        var value = attribute.ConstructorArguments[0].Value;

        if (value is not double cost || !double.IsFinite(cost) || cost < 0)
            throw new InvalidOperationException($"Invalid RAM cost on {method.ToDisplayString()}.");

        return cost;
    }
}

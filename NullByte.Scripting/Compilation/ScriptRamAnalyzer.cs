using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Compilation;

/// <summary>
/// Computes a script's static RAM cost: a base cost plus the
/// <see cref="RamCostAttribute"/> cost of every distinct ScriptApi method
/// used anywhere in the analyzed trees. Both invocations and method-group
/// references (for example aliasing <c>nb.HackAsync</c> into a delegate,
/// then calling the delegate) count, and overloads of one API function
/// count once (keyed by containing type + method name).
/// </summary>
internal static class ScriptRamAnalyzer
{
    public const double BaseCost = 1.6;

    public static double Calculate(CSharpCompilation compilation, IEnumerable<SyntaxTree> trees)
    {
        var ramCostAttribute = compilation.GetTypeByMetadataName(typeof(RamCostAttribute).FullName!);
        var counted = new HashSet<string>(StringComparer.Ordinal);
        var total = BaseCost;

        foreach (var tree in trees)
        {
            var semanticModel = compilation.GetSemanticModel(tree);

            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (node is not (InvocationExpressionSyntax or IdentifierNameSyntax or MemberAccessExpressionSyntax))
                    continue;

                if (semanticModel.GetSymbolInfo(node).Symbol is not IMethodSymbol symbol)
                    continue;

                if (!symbol.GetAttributes().Any(attribute =>
                        SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, ramCostAttribute)))
                    continue;

                var key = $"{symbol.ContainingType?.ToDisplayString()}::{symbol.Name}";
                if (counted.Add(key))
                    total += GetRamCost(symbol);
            }
        }

        return total;
    }

    private static double GetRamCost(IMethodSymbol method)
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

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Compilation;

/// <summary>
/// Computes a script's static RAM cost: a base cost plus the
/// <see cref="RamCostAttribute"/> cost of every distinct ScriptApi method
/// invoked anywhere in the analyzed trees.
/// </summary>
internal static class ScriptRamAnalyzer
{
    public const double BaseCost = 1.6;

    public static double Calculate(CSharpCompilation compilation, IEnumerable<SyntaxTree> trees)
    {
        var ramCostAttribute = compilation.GetTypeByMetadataName(typeof(RamCostAttribute).FullName!);
        var methods = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);

        foreach (var tree in trees)
        {
            var semanticModel = compilation.GetSemanticModel(tree);

            foreach (var invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (semanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol symbol)
                    continue;

                if (symbol.GetAttributes().Any(attribute =>
                        SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, ramCostAttribute)))
                    methods.Add(symbol);
            }
        }

        return BaseCost + methods.Sum(GetRamCost);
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

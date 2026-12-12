using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NullByte.Core.Scripting;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Compilation;

/// <summary>
/// Computes a script's static RAM cost: a base cost plus the
/// <see cref="RamCostAttribute"/> cost of every distinct ScriptApi method
/// used anywhere in the analyzed trees. Both invocations and method-group
/// references (for example aliasing <c>nb.HackAsync</c> into a delegate,
/// then calling the delegate) count, and overloads of one API function
/// count once (keyed by containing type + method name). The analysis also
/// reports the per-component breakdown (base cost first, then each distinct
/// API method in first-use order) so hosts can display where the cost comes from.
/// </summary>
internal static class ScriptRamAnalyzer
{
    public const double BaseCost = 1.6;

    private static readonly IReadOnlyDictionary<string, string> ApiPrefixes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [nameof(IScriptApi)] = "nb",
        [nameof(IScriptPlayerApi)] = "nb.Player",
        [nameof(IScriptFilesApi)] = "nb.Files",
        [nameof(IScriptBotnetApi)] = "nb.Botnet",
        [nameof(IScriptCloudApi)] = "nb.Cloud",
        [nameof(IScriptActivitiesApi)] = "nb.Activities",
        [nameof(IScriptFactionsApi)] = "nb.Factions",
        [nameof(IScriptAugmentationsApi)] = "nb.Augmentations"
    };

    public static double Calculate(CSharpCompilation compilation, IEnumerable<SyntaxTree> trees) =>
        Analyze(compilation, trees).Total;

    public static ScriptRamAnalysis Analyze(CSharpCompilation compilation, IEnumerable<SyntaxTree> trees)
    {
        var ramCostAttribute = compilation.GetTypeByMetadataName(typeof(RamCostAttribute).FullName!);
        var counted = new HashSet<string>(StringComparer.Ordinal);
        var breakdown = new List<ScriptRamCostEntry> { new("Base cost", BaseCost) };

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
                if (!counted.Add(key))
                    continue;

                breakdown.Add(new ScriptRamCostEntry(Describe(symbol), GetRamCost(symbol)));
            }
        }

        return new ScriptRamAnalysis(breakdown.Sum(entry => entry.RamCost), breakdown);
    }

    private static string Describe(IMethodSymbol symbol)
    {
        var methodName = symbol.Name.StartsWith("get_", StringComparison.Ordinal)
            ? symbol.Name[4..]
            : symbol.Name;
        var containingType = symbol.ContainingType?.Name ?? string.Empty;
        return ApiPrefixes.TryGetValue(containingType, out var prefix)
            ? $"{prefix}.{methodName}"
            : $"{containingType}.{methodName}";
    }

    private static double GetRamCost(IMethodSymbol method)
    {
        var attribute = method.GetAttributes()
            .First(attribute => attribute.AttributeClass?.ToDisplayString() == typeof(RamCostAttribute).FullName);

        if (attribute.ConstructorArguments.Length != 1)
            throw new InvalidOperationException($"Invalid RamCost attribute on {method.ToDisplayString()}.");

        var value = attribute.ConstructorArguments[0].Value;

        if (value is not double cost || !double.IsFinite(cost) || cost < 0)
            throw new InvalidOperationException($"Invalid RAM cost on {method.ToDisplayString()}.");

        return cost;
    }
}

internal sealed record ScriptRamAnalysis(double Total, IReadOnlyList<ScriptRamCostEntry> Breakdown);

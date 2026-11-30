using NullByte.Scripting.Compilation;

namespace NullByte.Tools.Balance;

/// <summary>
/// RAM costs for representative hacking scripts, measured by the production script compiler.
/// </summary>
public sealed record ScriptRamProfiles(double HackOnlyRamPerThread, double FullCycleRamPerThread)
{
    public static ScriptRamProfiles CreateDefault()
    {
        var compiler = new ScriptCompiler();

        return new ScriptRamProfiles(
            CompileRamCost(compiler, "await nb.Hack(\"target\");", "hack-only.cx"),
            CompileRamCost(
                compiler,
                """
                await nb.Hack("target");
                await nb.Grow("target");
                await nb.Weaken("target");
                """,
                "full-cycle.cx"));
    }

    private static double CompileRamCost(ScriptCompiler compiler, string source, string filename)
    {
        var result = compiler.Compile(source, filename);
        if (!result.Succeeded || result.Script is null)
        {
            var diagnostics = string.Join(
                Environment.NewLine,
                result.Diagnostics.Select(diagnostic => $"{diagnostic.Id}: {diagnostic.Message}"));
            throw new InvalidOperationException(
                $"Could not calculate RAM cost for representative script '{filename}':{Environment.NewLine}{diagnostics}");
        }

        return result.Script.RamCost;
    }
}

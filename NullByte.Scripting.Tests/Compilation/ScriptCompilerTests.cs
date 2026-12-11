using NullByte.Scripting.Compilation;

namespace NullByte.Scripting.Tests.Compilation;

public sealed class ScriptCompilerTests
{
    private readonly ScriptCompiler compiler = new();

    [Fact]
    public void Compile_HackOnlyScript_RamCostIsBasePlusHack()
    {
        var result = compiler.Compile("""await nb.HackAsync("target");""");

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString())));
        Assert.Equal(1.6 + 1.7, result.RamCost, precision: 6);
    }

    [Fact]
    public void Compile_ScriptCallingDistinctMethodsRepeatedly_CountsEachMethodOnce()
    {
        var result = compiler.Compile("""
            await nb.HackAsync("target");
            await nb.HackAsync("target");
            await nb.GrowAsync("target");
            nb.Print("done");
            nb.Print("done again");
            """);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString())));
        // Base 1.6 + Hack 1.7 + Grow 1.7 + Print(string) 0.1.
        Assert.Equal(1.6 + 1.7 + 1.7 + 0.1, result.RamCost, precision: 6);
    }

    [Fact]
    public void Compile_WhileTrueWithoutAwait_IsRejectedAsNonCooperativeLoop()
    {
        var result = compiler.Compile("""while (true) { }""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1009");
    }

    [Fact]
    public void Compile_WhileLoopAwaitingGameOperation_Succeeds()
    {
        var result = compiler.Compile("""
            var ok = true;
            while (ok) { await nb.SleepAsync(TimeSpan.FromSeconds(1)); ok = false; }
            """);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public void Compile_ReflectionAccess_IsRejected()
    {
        var result = compiler.Compile("""var methods = typeof(string).GetMethods();""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1007");
    }

    [Fact]
    public void Compile_BackgroundTaskRun_IsRejected()
    {
        var result = compiler.Compile("""_ = Task.Run(() => 1);""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1007");
    }

    [Fact]
    public void Compile_BlockingResultAccess_IsRejected()
    {
        var result = compiler.Compile("""var value = Task.FromResult(1).Result;""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1008");
    }

    [Fact]
    public void Compile_InvalidSyntax_ReportsDiagnosticInPlayerSource()
    {
        var result = compiler.Compile("this is not valid C#;");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.File == "script.cs");
    }
}

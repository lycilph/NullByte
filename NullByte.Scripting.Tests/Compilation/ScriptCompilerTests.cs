using NullByte.Scripting.Compilation;

namespace NullByte.Scripting.Tests.Compilation;

public sealed class ScriptCompilerTests
{
    private readonly ScriptCompiler compiler = new();

    [Fact]
    public async Task CompileAsync_HackOnlyScript_RamCostIsBasePlusHack()
    {
        var result = await CompileAsync("""await nb.Server.HackAsync("target");""");

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString())));
        Assert.Equal(1.6 + 1.7, result.RamCost, precision: 6);
        Assert.Equal(result.RamCost, result.RamBreakdown.Sum(component => component.CostGb), precision: 6);
        Assert.Equal(new RamCostComponent("Base script cost", 1.6), result.RamBreakdown[0]);
        Assert.Contains(new RamCostComponent("Server.HackAsync()", 1.7), result.RamBreakdown);
    }

    [Fact]
    public async Task CompileAsync_ScriptCallingDistinctMethodsRepeatedly_CountsEachMethodOnce()
    {
        var result = await CompileAsync("""
            await nb.Server.HackAsync("target");
            await nb.Server.HackAsync("target");
            await nb.Server.GrowAsync("target");
            nb.Print("done");
            nb.Print("done again");
            """);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString())));
        // Base 1.6 + Hack 1.7 + Grow 1.7 + Print 0.1.
        Assert.Equal(1.6 + 1.7 + 1.7 + 0.1, result.RamCost, precision: 6);
    }

    [Fact]
    public async Task CompileAsync_MethodGroupAlias_CountsApiMethodRamCost()
    {
        var result = await CompileAsync("""
            Func<string, int, Task<ScriptHackResult>> hack = nb.Server.HackAsync;
            _ = hack("target", 1);
            """);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString())));
        Assert.Equal(1.6 + 1.7, result.RamCost, precision: 6);
    }

    [Fact]
    public async Task CompileAsync_StorageOnlyScript_RamCostIsBasePlusStorage()
    {
        var result = await CompileAsync("""
            nb.Storage["target"] = "n00dles";
            nb.Storage["count"] = 1;
            """);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString())));
        Assert.Equal(1.6 + 0.1, result.RamCost, precision: 6);
    }

    [Fact]
    public async Task CompileAsync_PrintNull_Compiles()
    {
        var result = await CompileAsync("""nb.Print(null);""");

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public async Task CompileAsync_ObjectGetType_IsRejectedWithPlayerFile()
    {
        var result = await CompileAsync("""var type = 42.GetType();""");

        Assert.False(result.Succeeded);
        var diagnostic = Assert.Single(result.Diagnostics, item => item.Id == "NB1007");
        Assert.Equal("script.cs", diagnostic.File);
    }

    [Fact]
    public async Task CompileAsync_BannedAccessInDeclaration_ReportsPlayerFileAndLine()
    {
        var result = await CompileAsync("""
            nb.Print("ok");
            public static class Helper { public static void Run() { var m = typeof(string).GetMethods(); } }
            """);

        Assert.False(result.Succeeded);
        var diagnostic = Assert.Single(result.Diagnostics, item => item.Id == "NB1007");
        Assert.Equal("script.cs", diagnostic.File);
        Assert.True(diagnostic.Line >= 2, $"Expected declaration line, got {diagnostic.Line}.");
    }

    [Fact]
    public async Task CompileAsync_NameofBannedType_Compiles()
    {
        var result = await CompileAsync("""nb.Print(nameof(System.Environment));""");

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public async Task CompileAsync_TaskYieldLoop_IsRejectedAsNonCooperative()
    {
        var result = await CompileAsync("""while (true) { await Task.Yield(); }""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1009");
    }

    [Fact]
    public async Task CompileAsync_WhileTrueWithoutAwait_IsRejectedAsNonCooperativeLoop()
    {
        var result = await CompileAsync("""while (true) { }""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1009");
    }

    [Theory]
    [InlineData("while (true) { await Task.Yield(); }")]
    [InlineData("while (true) { await Task.Delay(1); }")]
    public async Task CompileAsync_LoopAwaitingNonCancellableTask_IsRejected(string source)
    {
        var result = await CompileAsync(source);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1009");
    }

    [Fact]
    public async Task CompileAsync_WhileLoopAwaitingGameOperation_Succeeds()
    {
        var result = await CompileAsync("""
            var ok = true;
            while (ok) { await nb.SleepAsync(TimeSpan.FromSeconds(1)); ok = false; }
            """);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public async Task CompileAsync_ReflectionAccess_IsRejected()
    {
        var result = await CompileAsync("""var methods = typeof(string).GetMethods();""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1007");
    }

    [Fact]
    public async Task CompileAsync_BackgroundTaskRun_IsRejected()
    {
        var result = await CompileAsync("""_ = Task.Run(() => 1);""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1007");
    }

    [Fact]
    public async Task CompileAsync_BlockingResultAccess_IsRejected()
    {
        var result = await CompileAsync("""var value = Task.FromResult(1).Result;""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1008");
    }

    [Fact]
    public async Task CompileAsync_InvalidSyntax_ReportsDiagnosticInPlayerSource()
    {
        var result = await CompileAsync("this is not valid C#;");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.File == "script.cs");
    }

    [Fact]
    public async Task CompileAsync_Include_SuppliesLibraryDeclarations()
    {
        var result = await CompileAsync(
            """
            #include "lib.cx"
            nb.Print(Lib.Value());
            """,
            readInclude: path => Task.FromResult<string?>(
                path == "lib.cx"
                    ? """public static class Lib { public static string Value() => "from-lib"; }"""
                    : null));

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.ToString())));
    }

    [Fact]
    public async Task CompileAsync_MissingInclude_IsRejected()
    {
        var result = await CompileAsync(
            """
            #include "missing.cx"
            nb.Print("x");
            """);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1001");
    }

    [Fact]
    public async Task CompileAsync_IncludeCycle_IsRejected()
    {
        var result = await CompileAsync(
            """
            #include "b.cx"
            nb.Print("x");
            """,
            filename: "main.cx",
            readInclude: path => Task.FromResult<string?>(
                path == "b.cx" ? "#include \"main.cx\"" : null));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1002");
    }

    [Fact]
    public async Task CompileAsync_IncludeWithTopLevelStatements_IsRejected()
    {
        var result = await CompileAsync(
            """
            #include "lib.cx"
            nb.Print("x");
            """,
            readInclude: path => Task.FromResult<string?>(
                path == "lib.cx" ? """nb.Print("runs");""" : null));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1006");
    }
    private Task<ScriptCompilation> CompileAsync(
        string source,
        string filename = "script.cs",
        Func<string, Task<string?>>? readInclude = null) =>
        compiler.CompileAsync(source, filename, readInclude, TestContext.Current.CancellationToken);
}

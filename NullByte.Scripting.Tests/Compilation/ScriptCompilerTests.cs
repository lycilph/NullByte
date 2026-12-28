using NullByte.Scripting.Compilation;

namespace NullByte.Scripting.Tests.Compilation;

public sealed class ScriptCompilerTests
{
    private readonly ScriptCompiler compiler = new();

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CompileAsync_HackOnlyScript_RamCostIsBasePlusHack()
    {
        var result = await CompileAsync("""await nb.Server.HackAsync("target");""");

        Assert.True(result.Succeeded, Describe(result));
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

        Assert.True(result.Succeeded, Describe(result));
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

        Assert.True(result.Succeeded, Describe(result));
        Assert.Equal(1.6 + 1.7, result.RamCost, precision: 6);
    }

    [Fact]
    public async Task CompileAsync_StorageOnlyScript_RamCostIsBasePlusStorage()
    {
        var result = await CompileAsync("""
            nb.Storage["target"] = "n00dles";
            nb.Storage["count"] = 1;
            """);

        Assert.True(result.Succeeded, Describe(result));
        Assert.Equal(1.6 + 0.1, result.RamCost, precision: 6);
    }

    [Fact]
    public async Task CompileAsync_PrintNull_Compiles()
    {
        var result = await CompileAsync("""nb.Print(null);""");

        Assert.True(result.Succeeded, Describe(result));
    }

    [Fact]
    public async Task CompileAsync_AllStructuredSurfaces_Compile()
    {
        var result = await CompileAsync("""
            using NullByte.ScriptApi;
            IScriptApi api = nb;
            _ = api.Args;
            _ = api.Player.Money;
            _ = await api.Player.GetSkillsAsync();
            _ = await api.Files.ListAsync();
            _ = await api.Botnet.NumberOfNodesAsync();
            _ = await api.Cloud.GetServersAsync();
            _ = await api.Activities.GetStatusAsync();
            _ = await api.Factions.GetFactionsAsync();
            _ = await api.Augmentations.GetAugmentationsAsync();
            _ = await api.Server.GetServerMaxRamAsync();
            _ = await api.Network.ScanAsync();
            _ = await api.Process.PsAsync();
            api.Storage["key"] = 1;
            api.Print("ok");
            await api.SleepAsync(TimeSpan.FromSeconds(1));
            """);

        Assert.True(result.Succeeded, Describe(result));
        Assert.True(result.RamCost > 1.6);
    }

    [Fact]
    public async Task CompileAsync_ObjectGetType_IsRejectedWithPlayerFile()
    {
        var result = await CompileAsync("""var type = 42.GetType();""");

        Assert.False(result.Succeeded);
        var diagnostic = Assert.Single(result.Diagnostics, item => item.Id == "NB1007");
        Assert.Equal("script.cs", diagnostic.File);
        Assert.Equal(ScriptDiagnosticSeverity.Error, diagnostic.Severity);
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

        Assert.True(result.Succeeded, Describe(result));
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

        Assert.True(result.Succeeded, Describe(result));
    }

    [Fact]
    public async Task CompileAsync_FiniteForLoopWithoutAwait_Succeeds()
    {
        var result = await CompileAsync("""
            for (var i = 0; i < 3; i++)
            {
                nb.Print(i);
            }
            """);

        Assert.True(result.Succeeded, Describe(result));
    }

    [Theory]
    [InlineData("""do { nb.Print("once"); } while (false);""")]
    [InlineData("""var i = 0; do { i++; } while (i < 3);""")]
    public async Task CompileAsync_BoundedDoWhileWithoutAwait_Succeeds(string source)
    {
        var result = await CompileAsync(source);

        Assert.True(result.Succeeded, Describe(result));
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Id == "NB1009");
    }

    [Fact]
    public async Task CompileAsync_DoWhileTrueWithoutAwait_IsRejectedAsNonCooperativeLoop()
    {
        var result = await CompileAsync("""do { } while (true);""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1009");
    }

    [Fact]
    public async Task CompileAsync_ReflectionAccess_IsRejected()
    {
        var result = await CompileAsync("""var methods = typeof(string).GetMethods();""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1007");
    }

    [Fact]
    public async Task CompileAsync_HostFileAccess_IsRejected()
    {
        var result = await CompileAsync("""var text = System.IO.File.ReadAllText("x");""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1007");
    }

    [Fact]
    public async Task CompileAsync_HostThreadAccess_IsRejected()
    {
        var result = await CompileAsync("""System.Threading.Thread.Sleep(1);""");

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
    public async Task CompileAsync_BlockingTaskWait_IsRejected()
    {
        var result = await CompileAsync("""Task.Delay(1).Wait();""");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1008");
    }

    [Fact]
    public async Task CompileAsync_BlockingMonitorWait_IsRejected()
    {
        var result = await CompileAsync("""
            using System.Threading;
            Monitor.Wait(new object());
            """);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1008");
    }

    [Fact]
    public async Task CompileAsync_InvalidSyntax_ReportsStructuredDiagnosticInPlayerSource()
    {
        var result = await CompileAsync("var value = missing;", "scripts/main.cx");

        Assert.False(result.Succeeded);
        var diagnostic = Assert.Single(result.Diagnostics, item => item.Id == "CS0103");
        Assert.Equal("scripts/main.cx", diagnostic.File);
        Assert.Equal(ScriptDiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(1, diagnostic.Line);
        Assert.True(diagnostic.Column > 0);
        Assert.True(diagnostic.EndLine >= diagnostic.Line);
        Assert.True(diagnostic.EndColumn > diagnostic.Column || diagnostic.EndLine > diagnostic.Line);
    }

    [Fact]
    public async Task CompileAsync_Warning_DoesNotPreventCompilationAndIsReported()
    {
        var result = await CompileAsync("""
            #warning keep-going
            nb.Print("ok");
            """);

        Assert.True(result.Succeeded, Describe(result));
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Id == "CS1030" &&
            diagnostic.Severity == ScriptDiagnosticSeverity.Warning);
        Assert.NotEmpty(result.Assembly);
    }

    [Fact]
    public async Task CompileAsync_CoreAssemblyReference_IsNotAvailableToPlayerCode()
    {
        var result = await CompileAsync("""
            var actor = typeof(NullByte.Core.Contracts.Actor);
            nb.Print(actor);
            """);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Severity == ScriptDiagnosticSeverity.Error);
    }

    [Fact]
    public async Task CompileAsync_ScriptingAssemblyReference_IsNotAvailableToPlayerCode()
    {
        var result = await CompileAsync("""
            var host = typeof(NullByte.Scripting.ScriptHost);
            nb.Print(host);
            """);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Severity == ScriptDiagnosticSeverity.Error);
    }

    [Fact]
    public async Task CompileAsync_InvalidRamMetadata_ReportsNB1010()
    {
        var result = await CompileAsync("""
            using NullByte.ScriptApi;
            [RamCost(-1)]
            static void Bad() { }
            Bad();
            """);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1010");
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

        Assert.True(result.Succeeded, Describe(result));
    }

    [Fact]
    public async Task CompileAsync_Include_CountsApiCostOnceAndReadsEachFileOnce()
    {
        var reads = 0;
        var result = await CompileAsync(
            """
            #include "lib.cx"
            #include "lib.cx"
            _ = await Helper.HackAsync(nb.Server);
            _ = await Helper.HackAsync(nb.Server);
            """,
            readInclude: path =>
            {
                Interlocked.Increment(ref reads);
                return Task.FromResult<string?>(
                    path == "lib.cx"
                        ? """
                          using System.Threading.Tasks;
                          using NullByte.ScriptApi;
                          public static class Helper
                          {
                              public static Task<ScriptHackResult> HackAsync(IScriptServerApi server) => server.HackAsync();
                          }
                          """
                        : null);
            });

        Assert.True(result.Succeeded, Describe(result));
        Assert.Equal(1, reads);
        Assert.Equal(1.6 + 1.7, result.RamCost, precision: 6);
        Assert.Single(result.RamBreakdown, component => component.Label == "Server.HackAsync()");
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

    [Fact]
    public async Task CompileAsync_InvalidIncludePath_IsRejected()
    {
        var result = await CompileAsync("""
            #include "../escape.cx"
            nb.Print("x");
            """);

        Assert.False(result.Succeeded);
        var diagnostic = Assert.Single(result.Diagnostics, item => item.Id == "NB1004");
        Assert.Equal("script.cs", diagnostic.File);
        Assert.Equal(1, diagnostic.Line);
    }

    [Fact]
    public async Task CompileAsync_MalformedInclude_IsRejected()
    {
        var result = await CompileAsync("""
            #include lib.cx
            nb.Print("x");
            """);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1005");
    }

    [Fact]
    public async Task CompileAsync_TooManyNestedIncludes_IsRejected()
    {
        var result = await CompileAsync(
            """
            #include "l1.cx"
            nb.Print("x");
            """,
            readInclude: path =>
            {
                var name = Path.GetFileNameWithoutExtension(path);
                var level = int.Parse(name[1..], System.Globalization.CultureInfo.InvariantCulture);
                var declaration = $"public static class L{level} {{ }}";
                var source = level < 9
                    ? $"#include \"l{level + 1}.cx\"\n" + declaration
                    : declaration;
                return Task.FromResult<string?>(source);
            });

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "NB1003");
    }

    [Fact]
    public async Task CompileAsync_EightIncludeLevels_Succeeds()
    {
        var result = await CompileAsync(
            """
            #include "l1.cx"
            nb.Print(L8.Value);
            """,
            readInclude: path =>
            {
                var name = Path.GetFileNameWithoutExtension(path);
                var level = int.Parse(name[1..], System.Globalization.CultureInfo.InvariantCulture);
                var source = level < 8
                    ? $"#include \"l{level + 1}.cx\"\n" + $"public static class L{level} {{ }}"
                    : "public static class L8 { public static string Value => \"ok\"; }";
                return Task.FromResult<string?>(source);
            });

        Assert.True(result.Succeeded, Describe(result));
    }

    [Fact]
    public async Task CompileAsync_IncludeDiagnostic_MapsToIncludedFileAndLine()
    {
        var result = await CompileAsync(
            """
            #include "lib.cx"
            nb.Print("x");
            """,
            readInclude: path => Task.FromResult<string?>(
                path == "lib.cx"
                    ? "public static class Lib\n{\n    public static void Bad()\n    {\n        var type = 1.GetType();\n    }\n}"
                    : null));

        Assert.False(result.Succeeded);
        var diagnostic = Assert.Single(result.Diagnostics, item => item.Id == "NB1007");
        Assert.Equal("lib.cx", diagnostic.File);
        Assert.Equal(5, diagnostic.Line);
        Assert.True(diagnostic.Column > 0);
    }

    [Fact]
    public async Task CompileAsync_DeclarationAfterTopLevelStatements_CompilesAndMapsDiagnostics()
    {
        var valid = await CompileAsync("""
            nb.Print("ok");
            public static class Helper { public static int Value => 1; }
            """);
        var invalid = await CompileAsync("""
            nb.Print("ok");
            public static class Helper { public static void Run() { var type = 1.GetType(); } }
            """);

        Assert.True(valid.Succeeded, Describe(valid));
        Assert.False(invalid.Succeeded);
        var diagnostic = Assert.Single(invalid.Diagnostics, item => item.Id == "NB1007");
        Assert.Equal("script.cs", diagnostic.File);
        Assert.Equal(2, diagnostic.Line);
    }

    private Task<ScriptCompilation> CompileAsync(
        string source,
        string filename = "script.cs",
        Func<string, Task<string?>>? readInclude = null) =>
        compiler.CompileAsync(source, filename, readInclude, TestCancellation);

    private static string Describe(ScriptCompilation compilation) =>
        string.Join(Environment.NewLine, compilation.Diagnostics.Select(diagnostic => diagnostic.ToString()));
}

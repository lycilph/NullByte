using NullByte.Scripting.Compilation;

namespace NullByte.Scripting.Tests;

public sealed class ScriptCompilationCacheTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetOrCompileAsync_SameSource_ReturnsCachedCompilation()
    {
        var cache = new ScriptCompilationCache();

        var first = await cache.GetOrCompileAsync("nb.Print(\"a\");", cancellationToken: TestCancellation);
        var second = await cache.GetOrCompileAsync("nb.Print(\"a\");", cancellationToken: TestCancellation);

        Assert.True(first.Succeeded);
        Assert.Same(first, second);
    }

    [Fact]
    public async Task GetOrCompileAsync_ChangedSource_CompilesAgain()
    {
        var cache = new ScriptCompilationCache();

        var first = await cache.GetOrCompileAsync("nb.Print(\"a\");", cancellationToken: TestCancellation);
        var second = await cache.GetOrCompileAsync("nb.Print(\"b\");", cancellationToken: TestCancellation);

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.NotSame(first, second);
    }

    [Fact]
    public async Task GetOrCompileAsync_ChangedInclude_CompilesAgain()
    {
        var cache = new ScriptCompilationCache();
        const string source = """
            #include "lib.cx"
            nb.Print(Lib.Value);
            """;
        var include = "public static class Lib { public static string Value => \"one\"; }";

        var first = await cache.GetOrCompileAsync(
            source,
            "main.cx",
            _ => Task.FromResult<string?>(include),
            TestCancellation);
        var second = await cache.GetOrCompileAsync(
            source,
            "main.cx",
            _ => Task.FromResult<string?>(include),
            TestCancellation);
        var third = await cache.GetOrCompileAsync(
            source,
            "main.cx",
            _ => Task.FromResult<string?>("public static class Lib { public static string Value => \"two\"; }"),
            TestCancellation);

        Assert.True(first.Succeeded);
        Assert.Same(first, second);
        Assert.True(third.Succeeded);
        Assert.NotSame(first, third);
    }

    [Fact]
    public async Task GetOrCompileAsync_MissingIncludeBecomesAvailable_DoesNotServeStaleFailure()
    {
        var cache = new ScriptCompilationCache();
        const string source = """
            #include "lib.cx"
            nb.Print("ok");
            """;

        var missing = await cache.GetOrCompileAsync(
            source,
            "main.cx",
            _ => Task.FromResult<string?>(null),
            TestCancellation);
        var created = await cache.GetOrCompileAsync(
            source,
            "main.cx",
            _ => Task.FromResult<string?>("public static class Lib { }"),
            TestCancellation);

        Assert.False(missing.Succeeded);
        Assert.Contains(missing.Diagnostics, diagnostic => diagnostic.Id == "NB1001");
        Assert.True(created.Succeeded);
    }

    [Fact]
    public async Task GetOrCompileAsync_SimultaneousSameInputs_ShareOneCompilation()
    {
        var cache = new ScriptCompilationCache();
        const string source = """
            #include "lib.cx"
            nb.Print(Lib.Value);
            """;
        var includeReadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseInclude = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = 0;

        Task<string?> ReadInclude(string _)
        {
            if (Interlocked.Increment(ref reads) == 2)
                includeReadStarted.TrySetResult();
            return releaseInclude.Task;
        }

        var firstTask = cache.GetOrCompileAsync(source, "main.cx", ReadInclude, TestCancellation);
        var secondTask = cache.GetOrCompileAsync(source, "main.cx", ReadInclude, TestCancellation);
        await includeReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        releaseInclude.SetResult("public static class Lib { public static string Value => \"shared\"; }");

        var results = await Task.WhenAll(firstTask, secondTask);

        Assert.True(results[0].Succeeded);
        Assert.Same(results[0], results[1]);
    }

    [Fact]
    public async Task GetOrCompileAsync_DifferentPathsWithSameSource_DoNotCollide()
    {
        var cache = new ScriptCompilationCache();

        var first = await cache.GetOrCompileAsync("nb.Print(\"a\");", "one.cs", cancellationToken: TestCancellation);
        var second = await cache.GetOrCompileAsync("nb.Print(\"a\");", "two.cs", cancellationToken: TestCancellation);

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.NotSame(first, second);
    }
}

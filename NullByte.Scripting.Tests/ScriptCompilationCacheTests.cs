using NullByte.Scripting.Compilation;

namespace NullByte.Scripting.Tests;

public sealed class ScriptCompilationCacheTests
{
    [Fact]
    public void GetOrCompile_SameSource_ReturnsCachedCompilation()
    {
        var cache = new ScriptCompilationCache();

        var first = cache.GetOrCompile("nb.Print(\"a\");");
        var second = cache.GetOrCompile("nb.Print(\"a\");");

        Assert.NotNull(first.Assembly);
        Assert.Same(first, second);
    }

    [Fact]
    public void GetOrCompile_ChangedSource_CompilesAgain()
    {
        var cache = new ScriptCompilationCache();

        var first = cache.GetOrCompile("nb.Print(\"a\");");
        var second = cache.GetOrCompile("nb.Print(\"b\");");

        Assert.NotSame(first, second);
    }
}

using NSubstitute;
using NullByte.Editor.Tests.Infrastructure;
using NullByte.Scripting.Compilation;
using NullByte.Scripting.Runtime;
using static NullByte.Editor.Tests.Infrastructure.EditorResponse;

namespace NullByte.Editor.Tests;

/// <summary>The "run" operation: it starts a script through the script service and reports how that went.</summary>
public sealed class EditorRunTests
{
    private static IScriptService ScriptServiceThatReturns(ScriptStartResult result)
    {
        var scripts = Substitute.For<IScriptService>();
        scripts
            .Start(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<int>())
            .Returns(result);

        return scripts;
    }

    [Fact]
    public async Task Run_starts_the_script_on_the_requested_server_with_the_arguments()
    {
        var scripts = ScriptServiceThatReturns(ScriptStartResult.Success(42, []));
        var editor = EditorTestSetup.CreateHarness(scripts);

        var response = await editor.SendAsync("run", "/home/test.cx", ("args", new[] { "foo", "bar" }));

        Assert.Null(Code(response));
        Assert.Equal(42, Result(response)["pid"]!.GetValue<int>());

        await scripts.Received(1).Start("home", "test.cx", Arg.Is<IReadOnlyList<string>>(args => args.SequenceEqual(new[] { "foo", "bar" })), 1);
    }

    [Fact]
    public async Task Run_without_arguments_starts_the_script_with_none()
    {
        var scripts = ScriptServiceThatReturns(ScriptStartResult.Success(1, []));
        var editor = EditorTestSetup.CreateHarness(scripts);

        var response = await editor.SendAsync("run", "/home/tools/test.cx");

        Assert.Null(Code(response));

        await scripts.Received(1).Start("home", "tools/test.cx", Arg.Is<IReadOnlyList<string>>(args => args.Count == 0), 1);
    }

    [Fact]
    public async Task Run_reports_a_compilation_failure_with_its_diagnostics()
    {
        var diagnostics = new[] { new ScriptDiagnostic("CS1002", "Expected ;", ScriptDiagnosticSeverity.Error, 3, 12, "test.cx", 3, 18) };
        var scripts = ScriptServiceThatReturns(ScriptStartResult.Failure("Compilation failed for 'test.cx'.", diagnostics));
        var editor = EditorTestSetup.CreateHarness(scripts);

        var response = await editor.SendAsync("run", "/home/test.cx", ("args", Array.Empty<string>()));

        var result = Result(response).AsObject();

        Assert.False(result["started"]!.GetValue<bool>());
        Assert.Equal(0, result["pid"]!.GetValue<int>());
        Assert.Equal("Compilation failed for 'test.cx'.", result["failureMessage"]!.GetValue<string>());

        var diagnostic = result["diagnostics"]![0]!;

        Assert.Equal("CS1002", diagnostic["id"]!.GetValue<string>());
        Assert.Equal("Expected ;", diagnostic["message"]!.GetValue<string>());
        Assert.Equal("Error", diagnostic["severity"]!.GetValue<string>());
        Assert.Equal(3, diagnostic["line"]!.GetValue<int>());
        Assert.Equal(12, diagnostic["column"]!.GetValue<int>());
        Assert.Equal("test.cx", diagnostic["file"]!.GetValue<string>());
        Assert.Equal(3, diagnostic["endLine"]!.GetValue<int>());
        Assert.Equal(18, diagnostic["endColumn"]!.GetValue<int>());
    }

    [Fact]
    public async Task Run_refuses_arguments_that_are_not_an_array_of_strings()
    {
        var scripts = ScriptServiceThatReturns(ScriptStartResult.Success(42, []));
        var editor = EditorTestSetup.CreateHarness(scripts);

        var response = await editor.SendAsync("run", "/home/test.cx", ("args", "not-an-array"));

        Assert.Equal("BadRequest", Code(response));

        await scripts.DidNotReceiveWithAnyArgs().Start(default!, default!, default!, default);
    }

    [Theory]
    [InlineData("/home")]
    [InlineData("/")]
    public async Task Run_refuses_a_path_that_is_not_a_script_file(string path)
    {
        var scripts = ScriptServiceThatReturns(ScriptStartResult.Success(42, []));
        var editor = EditorTestSetup.CreateHarness(scripts);

        var response = await editor.SendAsync("run", path, ("args", Array.Empty<string>()));

        Assert.Equal("BadRequest", Code(response));

        await scripts.DidNotReceiveWithAnyArgs().Start(default!, default!, default!, default);
    }
}

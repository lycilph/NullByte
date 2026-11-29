using NullByte.Editor.Tests.Infrastructure;
using static NullByte.Editor.Tests.Infrastructure.EditorResponse;

namespace NullByte.Editor.Tests;

/// <summary>The language operations: diagnose, complete, hover, signatureHelp and definition.</summary>
public sealed class EditorLanguageOperationsTests
{
    private const string Library = """
        using NullByte.Core.Scripting;

        public static class Util
        {
            public static void Greet(INullByteApi nb, string name) => nb.Print($"hello {name}");
        }
        """;

    private const string ScriptUsingTheLibrary = "#include \"lib/util.cx\"\nUtil.Greet(nb, \"x\");";

    // ---- diagnose ----

    [Fact]
    public async Task Diagnose_reports_the_full_range_of_an_error()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendAsync("diagnose", "/home/test.cx", ("content", "nb.Print(missingValue);"));

        Assert.Null(Code(response));

        var diagnostic = Assert.Single(Result(response)["diagnostics"]!.AsArray(), item => item!["id"]!.GetValue<string>() == "CS0103");

        Assert.Equal(1, diagnostic!["line"]!.GetValue<int>());
        Assert.Equal(10, diagnostic["column"]!.GetValue<int>());
        Assert.Equal(1, diagnostic["endLine"]!.GetValue<int>());
        Assert.Equal(22, diagnostic["endColumn"]!.GetValue<int>());
    }

    [Fact]
    public async Task Diagnose_of_a_valid_script_has_no_diagnostics_and_a_ram_cost()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendAsync("diagnose", "/home/test.cx", ("content", "var x = 1; x += 1;"));

        var diagnostics = Result(response)["diagnostics"]!.AsArray();
        Assert.Empty(diagnostics);
        Assert.Equal(1.6, Result(response)["ramCost"]!.GetValue<double>(), precision: 4);
    }

    [Fact]
    public async Task Diagnose_accepts_nested_paths()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendAsync("diagnose", "/home/tools/a.cx", ("content", "var a = ;"));

        Assert.Null(Code(response));
        Assert.NotEmpty(Result(response)["diagnostics"]!.AsArray());
    }

    [Theory]
    [InlineData("/home")]
    [InlineData("/")]
    public async Task Diagnose_refuses_a_path_that_is_not_a_file(string path)
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendAsync("diagnose", path, ("content", "var x = 1;"));

        Assert.Equal("BadRequest", Code(response));
        Assert.Equal("Expected the path of a file.", Message(response));
    }

    [Fact]
    public async Task Diagnose_reads_included_libraries_from_the_game()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "lib/util.cx", Library);

        var response = await editor.SendAsync("diagnose", "/home/main.cx", ("content", ScriptUsingTheLibrary));

        Assert.Empty(Result(response)["diagnostics"]!.AsArray());
    }

    [Fact]
    public async Task Diagnose_reports_a_missing_include()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendAsync("diagnose", "/home/main.cx", ("content", ScriptUsingTheLibrary));

        Assert.Contains(Result(response)["diagnostics"]!.AsArray(), item => item!["id"]!.GetValue<string>() == "NB1001");
    }

    [Fact]
    public async Task Diagnose_with_includes_says_nothing_while_no_game_is_running()
    {
        var editor = EditorTestSetup.CreateHarness(gameRunning: false);

        var response = await editor.SendAsync("diagnose", "/home/main.cx", ("content", ScriptUsingTheLibrary));

        Assert.Null(Code(response));
        Assert.Empty(Result(response)["diagnostics"]!.AsArray());
        Assert.Equal(0.0, Result(response)["ramCost"]!.GetValue<double>());
    }

    // ---- complete, hover, signatureHelp and definition ----

    [Fact]
    public async Task Complete_lists_the_members_of_the_player_api()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendAsync("complete", "/home/test.cx", ("content", "nb."), ("offset", 3));

        Assert.Null(Code(response));
        Assert.Contains(Result(response)["items"]!.AsArray(), item => item!["insertText"]!.GetValue<string>() == "Player");
    }

    [Fact]
    public async Task Complete_after_an_included_type_lists_its_members()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "lib/util.cx", Library);
        const string content = "#include \"lib/util.cx\"\nUtil.";

        var response = await editor.SendAsync("complete", "/home/main.cx", ("content", content), ("offset", content.Length));

        Assert.Contains(Result(response)["items"]!.AsArray(), item => item!["insertText"]!.GetValue<string>() == "Greet");
    }

    [Fact]
    public async Task Hover_describes_the_member_under_the_offset()
    {
        var editor = EditorTestSetup.CreateHarness();
        const string content = "nb.Player.Skills.Hacking.Level";

        var response = await editor.SendAsync("hover", "/home/test.cx", ("content", content), ("offset", content.IndexOf("Level", StringComparison.Ordinal) + 1));

        Assert.Contains("Level", Result(response)["hover"]!["signature"]!.GetValue<string>());
    }

    [Fact]
    public async Task Hover_over_nothing_gives_no_hover()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendAsync("hover", "/home/test.cx", ("content", "   "), ("offset", 1));

        Assert.Null(Code(response));
        Assert.Null(Result(response)["hover"]);
    }

    [Fact]
    public async Task SignatureHelp_inside_a_call_shows_the_signature()
    {
        var editor = EditorTestSetup.CreateHarness();
        const string content = "nb.Hack(";

        var response = await editor.SendAsync("signatureHelp", "/home/test.cx", ("content", content), ("offset", content.Length));

        Assert.NotEmpty(Result(response)["help"]!["signatures"]!.AsArray());
    }

    [Fact]
    public async Task Definition_of_an_included_method_points_into_the_library()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "lib/util.cx", Library);

        var response = await editor.SendAsync(
            "definition",
            "/home/main.cx",
            ("content", ScriptUsingTheLibrary),
            ("offset", ScriptUsingTheLibrary.IndexOf("Greet", StringComparison.Ordinal) + 1));

        Assert.Equal("lib/util.cx", Result(response)["definition"]!["file"]!.GetValue<string>());
    }

    [Fact]
    public async Task Language_requests_without_an_offset_are_bad_requests()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendAsync("complete", "/home/test.cx", ("content", "nb."));

        Assert.Equal("BadRequest", Code(response));
        Assert.Equal("Missing 'offset'.", Message(response));
    }
}

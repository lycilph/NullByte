using NullByte.Core.Scripting;

namespace NullByte.Scripting.Tests.LanguageService;

public sealed partial class ScriptLanguageServiceTests
{
    [Fact]
    public async Task GetRamCostAsync_WhenScriptUsesApiMember_ReturnsBaseAndMemberBreakdown()
    {
        const string source = "await nb.Server.HackAsync();";
        var request = new ScriptLanguageRequest(
            "ram-cost",
            "scripts/main.cx",
            source,
            source.Length,
            1,
            []);

        var result = await service.GetRamCostAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(3.3, result.TotalGb!.Value, precision: 6);
        Assert.Contains(result.Breakdown, item => item.Label == "Base script cost" && item.CostGb == 1.6);
        Assert.Contains(result.Breakdown, item => item.Label == "Server.HackAsync()" && item.CostGb == 1.7);
        Assert.DoesNotContain(result.Diagnostics, item => item.Severity == ScriptDiagnosticSeverity.Error);
    }

    [Fact]
    public async Task GetRamCostAsync_WhenApiMemberIsInIncludedFile_IncludesItsCostOnce()
    {
        const string source = "#include \"scripts/helpers.cx\"";
        const string includedSource =
            "public static class IncludedHelper { " +
            "public static System.Threading.Tasks.Task<NullByte.ScriptApi.ScriptHackResult> Run(" +
            "NullByte.ScriptApi.IScriptServerApi server) => server.HackAsync(); }";
        var request = new ScriptLanguageRequest(
            "ram-cost-include",
            "scripts/main.cx",
            source,
            source.Length,
            1,
            [new ScriptSourceFile("scripts/helpers.cx", includedSource)]);

        var result = await service.GetRamCostAsync(request, TestContext.Current.CancellationToken);

        Assert.True(
            result.TotalGb.HasValue,
            string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        Assert.Equal(3.3, result.TotalGb!.Value, precision: 6);
        Assert.Single(result.Breakdown, item => item.Label == "Server.HackAsync()");
    }

    [Fact]
    public async Task GetRamCostAsync_WhenScriptHasCompilerError_ReturnsDiagnosticsWithoutCost()
    {
        const string source = "var value = missing;";
        var request = new ScriptLanguageRequest(
            "ram-cost-invalid",
            "scripts/main.cx",
            source,
            source.Length,
            1,
            []);

        var result = await service.GetRamCostAsync(request, TestContext.Current.CancellationToken);

        Assert.Null(result.TotalGb);
        Assert.Empty(result.Breakdown);
        Assert.Contains(result.Diagnostics, item => item.Id == "CS0103"
            && item.Severity == ScriptDiagnosticSeverity.Error);
    }
}

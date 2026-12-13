using NullByte.Core.Scripting;

namespace NullByte.Core.Tests.Scripting;

public sealed class ScriptDiagnosticInfoTests
{
    [Fact]
    public void ToString_WithPosition_FormatsFileLineColumnSeverityAndId()
    {
        var diagnostic = new ScriptDiagnosticInfo(
            "NB1007", "Banned access.", ScriptDiagnosticSeverity.Error, 3, 9, "scripts/tool.cs");

        Assert.Equal("scripts/tool.cs(3,9): error NB1007: Banned access.", diagnostic.ToString());
    }

    [Fact]
    public void ToString_WithoutPosition_FormatsSeverityAndIdOnly()
    {
        var diagnostic = new ScriptDiagnosticInfo(
            "NB1001", "Missing include.", ScriptDiagnosticSeverity.Warning, 0, 0);

        Assert.Equal("warning NB1001: Missing include.", diagnostic.ToString());
    }

    [Fact]
    public void ToString_WithPositionButNoFile_UsesDefaultScriptName()
    {
        var diagnostic = new ScriptDiagnosticInfo(
            "CS1002", "; expected", ScriptDiagnosticSeverity.Error, 1, 5);

        Assert.Equal("script.cs(1,5): error CS1002: ; expected", diagnostic.ToString());
    }
}

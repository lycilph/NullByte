using Architecture.Tests.Infrastructure;
using ArchUnitNET.Domain;
using ArchUnitNET.xUnitV3;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Architecture.Tests;

public class LayerTests : BaseTest
{
    private static readonly IObjectProvider<IType> DomainLayer =
        Types().That().ResideInAssembly(DomainAssembly).As("Domain layer");

    private static readonly IObjectProvider<IType> CoreLayer =
        Types().That().ResideInAssembly(CoreAssembly).As("Core layer");

    private static readonly IObjectProvider<IType> ContentLayer =
        Types().That().ResideInAssembly(ContentAssembly).As("Content layer");

    private static readonly IObjectProvider<IType> PresentationLayer =
        Types().That().ResideInAssembly(PresentationAssembly).As("Presentation layer");

    private static readonly IObjectProvider<IType> ScriptApiLayer =
        Types().That().ResideInAssembly(ScriptApiAssembly).As("Script API layer");

    [Fact]
    public void Check_DomainLayer_DoesNotDependOnCoreLayer()
    {
        Types().That().Are(DomainLayer).Should()
            .NotDependOnAny(CoreLayer)
            .Check(Architecture);
    }

    [Fact]
    public void Check_ScriptApiLayer_DoesNotDependOnInternalLayers()
    {
        Types().That().Are(ScriptApiLayer).Should()
            .NotDependOnAny(CoreLayer)
            .Check(Architecture);

        Types().That().Are(ScriptApiLayer).Should()
            .NotDependOnAny(DomainLayer)
            .Check(Architecture);

        Types().That().Are(ScriptApiLayer).Should()
            .NotDependOnAny(ContentLayer)
            .Check(Architecture);

        Types().That().Are(ScriptApiLayer).Should()
            .NotDependOnAny(PresentationLayer)
            .Check(Architecture);
    }
}

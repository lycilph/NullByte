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
    public void Check_PresentationLayer_DoesNotDependOnInternalLayers()
    {
        CheckLayerDoesNotDependOn(PresentationLayer, DomainLayer);
        CheckLayerDoesNotDependOn(PresentationLayer, ContentLayer);
        CheckLayerDoesNotDependOn(PresentationLayer, ScriptApiLayer);
    }

    [Fact]
    public void Check_CoreLayer_DoesNotDependOnPresentationOrContentLayers()
    {
        CheckLayerDoesNotDependOn(CoreLayer, PresentationLayer);
        CheckLayerDoesNotDependOn(CoreLayer, ContentLayer);
    }

    [Fact]
    public void Check_DomainLayer_DoesNotDependOnInternalLayers()
    {
        CheckLayerDoesNotDependOn(DomainLayer, PresentationLayer);
        CheckLayerDoesNotDependOn(DomainLayer, CoreLayer);
        CheckLayerDoesNotDependOn(DomainLayer, ContentLayer);
        CheckLayerDoesNotDependOn(DomainLayer, ScriptApiLayer);
    }

    [Fact]
    public void Check_ContentLayer_DoesNotDependOnInternalLayers()
    {
        CheckLayerDoesNotDependOn(ContentLayer, PresentationLayer);
        CheckLayerDoesNotDependOn(ContentLayer, CoreLayer);
        CheckLayerDoesNotDependOn(ContentLayer, DomainLayer);
        CheckLayerDoesNotDependOn(ContentLayer, ScriptApiLayer);
    }

    [Fact]
    public void Check_ScriptApiLayer_DoesNotDependOnInternalLayers()
    {
        CheckLayerDoesNotDependOn(ScriptApiLayer, CoreLayer);
        CheckLayerDoesNotDependOn(ScriptApiLayer, DomainLayer);
        CheckLayerDoesNotDependOn(ScriptApiLayer, ContentLayer);
        CheckLayerDoesNotDependOn(ScriptApiLayer, PresentationLayer);
    }

    private static void CheckLayerDoesNotDependOn(
        IObjectProvider<IType> layer,
        IObjectProvider<IType> dependency)
    {
        Types().That().Are(layer).Should()
            .NotDependOnAny(dependency)
            .Check(Architecture);
    }
}

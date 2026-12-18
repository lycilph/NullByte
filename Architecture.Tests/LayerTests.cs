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

    private static readonly IObjectProvider<IType> ContentEditorLayer =
        Types().That().ResideInAssembly(ContentEditorAssembly).As("Content editor layer");

    private static readonly IObjectProvider<IType> PresentationLayer =
        Types().That().ResideInAssembly(PresentationAssembly).As("Presentation layer");

    private static readonly IObjectProvider<IType> InfrastructureLayer =
        Types().That().ResideInAssembly(InfrastructureAssembly).As("Infrastructure layer");

    private static readonly IObjectProvider<IType> ScriptApiLayer =
        Types().That().ResideInAssembly(ScriptApiAssembly).As("Script API layer");

    private static readonly IObjectProvider<IType> ScriptingLayer =
        Types().That().ResideInAssembly(ScriptingAssembly).As("Scripting layer");

    [Fact]
    public void Check_PresentationLayer_DoesNotDependOnInternalLayers()
    {
        CheckLayerDoesNotDependOn(PresentationLayer, DomainLayer);
        CheckLayerDoesNotDependOn(PresentationLayer, ContentLayer);
        CheckLayerDoesNotDependOn(PresentationLayer, ScriptApiLayer);
    }

    [Fact]
    public void Check_ContentEditorLayer_DoesNotDependOnForbiddenLayers()
    {
        CheckLayerDoesNotDependOn(ContentEditorLayer, DomainLayer);
        CheckLayerDoesNotDependOn(ContentEditorLayer, CoreLayer);
        CheckLayerDoesNotDependOn(ContentEditorLayer, ScriptingLayer);
        CheckLayerDoesNotDependOn(ContentEditorLayer, ScriptApiLayer);

        // CommunityToolkit.Mvvm emits identically named helper types into both WPF assemblies.
        // ArchUnitNET conflates those generated types, so check the compiled assembly reference instead.
        Assert.DoesNotContain(
            PresentationAssembly.GetName().Name,
            ContentEditorAssembly.GetReferencedAssemblies().Select(assembly => assembly.Name));
    }

    [Fact]
    public void Check_CoreLayer_DoesNotDependOnPresentationOrContentLayers()
    {
        CheckLayerDoesNotDependOn(CoreLayer, PresentationLayer);
        CheckLayerDoesNotDependOn(CoreLayer, ContentLayer);
        CheckLayerDoesNotDependOn(CoreLayer, InfrastructureLayer);
        CheckLayerDoesNotDependOn(CoreLayer, ScriptApiLayer);
        CheckLayerDoesNotDependOn(CoreLayer, ScriptingLayer);
    }

    [Fact]
    public void Check_DomainLayer_DoesNotDependOnInternalLayers()
    {
        CheckLayerDoesNotDependOn(DomainLayer, PresentationLayer);
        CheckLayerDoesNotDependOn(DomainLayer, CoreLayer);
        CheckLayerDoesNotDependOn(DomainLayer, ContentLayer);
        CheckLayerDoesNotDependOn(DomainLayer, ScriptApiLayer);
        CheckLayerDoesNotDependOn(DomainLayer, InfrastructureLayer);
        CheckLayerDoesNotDependOn(DomainLayer, ScriptingLayer);
    }

    [Fact]
    public void Check_ContentLayer_DoesNotDependOnInternalLayers()
    {
        CheckLayerDoesNotDependOn(ContentLayer, PresentationLayer);
        CheckLayerDoesNotDependOn(ContentLayer, CoreLayer);
        CheckLayerDoesNotDependOn(ContentLayer, DomainLayer);
        CheckLayerDoesNotDependOn(ContentLayer, ScriptApiLayer);
        CheckLayerDoesNotDependOn(ContentLayer, ScriptingLayer);
    }

    [Fact]
    public void Check_InfrastructureLayer_DoesNotDependOnPresentationDomainOrScriptApi()
    {
        CheckLayerDoesNotDependOn(InfrastructureLayer, PresentationLayer);
        CheckLayerDoesNotDependOn(InfrastructureLayer, DomainLayer);
        CheckLayerDoesNotDependOn(InfrastructureLayer, ScriptApiLayer);
        CheckLayerDoesNotDependOn(InfrastructureLayer, ScriptingLayer);
    }

    [Fact]
    public void Check_ScriptApiLayer_DoesNotDependOnInternalLayers()
    {
        CheckLayerDoesNotDependOn(ScriptApiLayer, CoreLayer);
        CheckLayerDoesNotDependOn(ScriptApiLayer, DomainLayer);
        CheckLayerDoesNotDependOn(ScriptApiLayer, ContentLayer);
        CheckLayerDoesNotDependOn(ScriptApiLayer, PresentationLayer);
        CheckLayerDoesNotDependOn(ScriptApiLayer, InfrastructureLayer);
        CheckLayerDoesNotDependOn(ScriptApiLayer, ScriptingLayer);
    }

    [Fact]
    public void Check_ScriptingLayer_DoesNotDependOnDomainOrPresentation()
    {
        CheckLayerDoesNotDependOn(ScriptingLayer, DomainLayer);
        CheckLayerDoesNotDependOn(ScriptingLayer, PresentationLayer);
        CheckLayerDoesNotDependOn(ScriptingLayer, ContentLayer);
        CheckLayerDoesNotDependOn(ScriptingLayer, InfrastructureLayer);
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

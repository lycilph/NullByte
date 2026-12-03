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

    [Fact]
    public void DomainLayer_ShouldNotDependOn_CoreLayer()
    {
        Types().That().Are(DomainLayer).Should()
            .NotDependOnAny(CoreLayer)
            .Check(Architecture);
    }
}

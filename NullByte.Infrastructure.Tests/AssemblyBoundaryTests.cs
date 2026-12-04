using NullByte.Infrastructure;

namespace NullByte.Infrastructure.Tests;

public class AssemblyBoundaryTests
{
    [Fact]
    public void InfrastructureAssembly_DoesNotReferenceForbiddenLayers()
    {
        var referencedAssemblies = typeof(InfrastructureAssemblyMarker).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.DoesNotContain("NullByte", referencedAssemblies);
        Assert.DoesNotContain("NullByte.Domain", referencedAssemblies);
        Assert.DoesNotContain("NullByte.ScriptApi", referencedAssemblies);
    }
}

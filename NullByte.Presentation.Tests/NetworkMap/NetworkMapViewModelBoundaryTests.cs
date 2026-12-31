using NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;
using System.Reflection;

namespace NullByte.Presentation.Tests.NetworkMap;

public sealed class NetworkMapViewModelBoundaryTests
{
    private const string NetworkMapViewModelsNamespace = "NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap";
    private const string WpfNamespace = "System.Windows";
    private const string NodifyNamespace = "Nodify";

    [Fact]
    public void NetworkMapViewModels_DoNotReferenceWpfOrNodifyTypes()
    {
        var assembly = typeof(NetworkMapPageViewModel).Assembly;
        var types = assembly.GetTypes()
            .Where(type => type.Namespace == NetworkMapViewModelsNamespace)
            .ToArray();

        Assert.NotEmpty(types);
        foreach (var type in types)
        {
            AssertNotForbidden(type.BaseType, type);
            foreach (var implemented in type.GetInterfaces())
                AssertNotForbidden(implemented, type);
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                AssertNotForbidden(field.FieldType, type);
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                AssertNotForbidden(property.PropertyType, type);
            foreach (var constructor in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                foreach (var parameter in constructor.GetParameters())
                    AssertNotForbidden(parameter.ParameterType, type);
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                AssertNotForbidden(method.ReturnType, type);
                foreach (var parameter in method.GetParameters())
                    AssertNotForbidden(parameter.ParameterType, type);
            }
        }
    }

    private static void AssertNotForbidden(Type? candidate, Type owner)
    {
        if (candidate is null || candidate.IsGenericParameter)
            return;
        if (candidate.HasElementType)
        {
            AssertNotForbidden(candidate.GetElementType(), owner);
            return;
        }
        if (candidate.IsGenericType)
        {
            foreach (var argument in candidate.GetGenericArguments())
                AssertNotForbidden(argument, owner);
        }
        if (candidate.Namespace is { } ns
            && (ns == WpfNamespace || ns.StartsWith(WpfNamespace + ".", StringComparison.Ordinal)
                || ns == NodifyNamespace || ns.StartsWith(NodifyNamespace + ".", StringComparison.Ordinal)))
        {
            Assert.Fail($"{owner.FullName} references forbidden WPF/Nodify type {candidate.FullName}.");
        }
    }
}

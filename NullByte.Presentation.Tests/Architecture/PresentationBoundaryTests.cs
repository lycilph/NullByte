using NullByte.Presentation.Shared.Controls;
using NullByte.Presentation.ViewModels;
using System.Reflection;

namespace NullByte.Presentation.Tests.Architecture;

public sealed class PresentationBoundaryTests
{
    private const string SharedPrefix = "NullByte.Presentation.Shared";
    private const string InterfacePrefix = "NullByte.Presentation.Interfaces";
    private const string ClassicPrefix = "NullByte.Presentation.Interfaces.Classic";
    private const string EnhancedPrefix = "NullByte.Presentation.Interfaces.Enhanced";

    [Fact]
    public void SharedTypes_DoNotReferenceInterfaceNamespaces()
    {
        var assembly = typeof(TerminalSurface).Assembly;
        var sharedTypes = TypesIn(assembly, SharedPrefix);

        Assert.NotEmpty(sharedTypes);
        AssertNoMemberReferences(sharedTypes, InterfacePrefix);
    }

    [Fact]
    public void InterfaceNamespaces_DoNotReferenceEachOther()
    {
        var assembly = typeof(TerminalSurface).Assembly;
        var classicTypes = TypesIn(assembly, ClassicPrefix);
        var enhancedTypes = TypesIn(assembly, EnhancedPrefix);

        Assert.NotEmpty(classicTypes);
        Assert.NotEmpty(enhancedTypes);
        AssertNoMemberReferences(classicTypes, EnhancedPrefix);
        AssertNoMemberReferences(enhancedTypes, ClassicPrefix);
    }

    [Fact]
    public void HostViewModel_DoesNotReferenceInterfaceTypes()
    {
        var types = new[] { typeof(MainWindowViewModel) };

        AssertNoMemberReferences(types, InterfacePrefix);
    }

    private static Type[] TypesIn(Assembly assembly, string namespacePrefix) =>
        assembly.GetTypes()
            .Where(type => type.Namespace?.StartsWith(namespacePrefix, StringComparison.Ordinal) == true)
            .ToArray();

    private static void AssertNoMemberReferences(IEnumerable<Type> types, string forbiddenNamespacePrefix)
    {
        foreach (var type in types)
        {
            AssertNotForbidden(type.BaseType, type, forbiddenNamespacePrefix);
            foreach (var implemented in type.GetInterfaces())
                AssertNotForbidden(implemented, type, forbiddenNamespacePrefix);
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                AssertNotForbidden(field.FieldType, type, forbiddenNamespacePrefix);
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                AssertNotForbidden(property.PropertyType, type, forbiddenNamespacePrefix);
            foreach (var constructor in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                foreach (var parameter in constructor.GetParameters())
                    AssertNotForbidden(parameter.ParameterType, type, forbiddenNamespacePrefix);
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                AssertNotForbidden(method.ReturnType, type, forbiddenNamespacePrefix);
                foreach (var parameter in method.GetParameters())
                    AssertNotForbidden(parameter.ParameterType, type, forbiddenNamespacePrefix);
            }
            foreach (var @event in type.GetEvents(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                AssertNotForbidden(@event.EventHandlerType, type, forbiddenNamespacePrefix);
        }
    }

    private static void AssertNotForbidden(Type? candidate, Type owner, string forbiddenNamespacePrefix)
    {
        if (candidate is null)
            return;
        if (candidate.IsGenericParameter)
            return;
        if (candidate.HasElementType)
        {
            AssertNotForbidden(candidate.GetElementType(), owner, forbiddenNamespacePrefix);
            return;
        }
        if (candidate.IsGenericType)
        {
            foreach (var argument in candidate.GetGenericArguments())
                AssertNotForbidden(argument, owner, forbiddenNamespacePrefix);
        }
        if (candidate.Namespace?.StartsWith(forbiddenNamespacePrefix, StringComparison.Ordinal) == true)
        {
            Assert.Fail($"{owner.FullName} references forbidden type {candidate.FullName}.");
        }
    }
}

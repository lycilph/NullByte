using System.Diagnostics;
using NullByte.Core.Domain;
using Xunit;

namespace NullByte.Core.Tests.Domain;

public sealed class DebuggerDisplayTests
{
    [Fact]
    public void DomainTypes_HaveDebuggerDisplayAttributes()
    {
        var domainTypes = typeof(Player).Assembly.GetTypes()
            .Where(type =>
                (type.Namespace is "NullByte.Core.Domain" or "NullByte.Core.Domain.Activities") &&
                !type.IsEnum &&
                !type.IsInterface &&
                !type.IsNested &&
                !(type.IsAbstract && type.IsSealed));

        var missingAttributes = domainTypes
            .Where(type => !type.IsDefined(typeof(DebuggerDisplayAttribute), inherit: false))
            .Select(type => type.FullName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            missingAttributes.Length == 0,
            $"Domain types without DebuggerDisplay: {string.Join(", ", missingAttributes)}");
    }
}

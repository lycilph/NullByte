using ArchUnitNET.Loader;
using NullByte.Core.Terminal;
using NullByte.Domain;
using NullByte.Views;
using System.Reflection;

namespace Architecture.Tests.Infrastructure;

public abstract class BaseTest
{
    protected static readonly Assembly PresentationAssembly = typeof(ShellWindow).Assembly;
    protected static readonly Assembly CoreAssembly = typeof(ITerminalSession).Assembly;
    protected static readonly Assembly DomainAssembly = typeof(IDomain).Assembly;

    protected static readonly ArchUnitNET.Domain.Architecture Architecture = new ArchLoader()
        .LoadAssemblies(
            PresentationAssembly,
            CoreAssembly,
            DomainAssembly)
        .Build();
}

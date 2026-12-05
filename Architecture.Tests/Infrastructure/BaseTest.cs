using ArchUnitNET.Loader;
using NullByte.Content.Network;
using NullByte.Core;
using NullByte.Domain;
using NullByte.Infrastructure;
using NullByte.ScriptApi;
using System.Reflection;

namespace Architecture.Tests.Infrastructure;

public abstract class BaseTest
{
    protected static readonly Assembly PresentationAssembly = typeof(PresentationAssemblyMarker).Assembly;
    protected static readonly Assembly CoreAssembly = typeof(CoreAssemblyMarker).Assembly;
    protected static readonly Assembly DomainAssembly = typeof(GameState).Assembly;
    protected static readonly Assembly ContentAssembly = typeof(NetworkContentDefinition).Assembly;
    protected static readonly Assembly ScriptApiAssembly = typeof(IScriptApi).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(InfrastructureAssemblyMarker).Assembly;

    protected static readonly ArchUnitNET.Domain.Architecture Architecture = new ArchLoader()
        .LoadAssemblies(
            PresentationAssembly,
            CoreAssembly,
            DomainAssembly,
            ContentAssembly,
            ScriptApiAssembly,
            InfrastructureAssembly)
        .Build();
}

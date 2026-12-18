using ArchUnitNET.Loader;
using NullByte.Content;
using NullByte.ContentEditor;
using NullByte.Core;
using NullByte.Domain;
using NullByte.Infrastructure;
using NullByte.Presentation;
using NullByte.ScriptApi;
using NullByte.Scripting;
using System.Reflection;

namespace Architecture.Tests.Infrastructure;

public abstract class BaseTest
{
    protected static readonly Assembly PresentationAssembly = typeof(PresentationAssemblyMarker).Assembly;
    protected static readonly Assembly CoreAssembly = typeof(CoreAssemblyMarker).Assembly;
    protected static readonly Assembly DomainAssembly = typeof(DomainAssemblyMarker).Assembly;
    protected static readonly Assembly ContentAssembly = typeof(ContentAssemblyMarker).Assembly;
    protected static readonly Assembly ContentEditorAssembly = typeof(ContentEditorAssemblyMarker).Assembly;
    protected static readonly Assembly ScriptApiAssembly = typeof(ScriptApiAssemblyMarker).Assembly;
    protected static readonly Assembly ScriptingAssembly = typeof(ScriptingAssemblyMarker).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(InfrastructureAssemblyMarker).Assembly;

    protected static readonly ArchUnitNET.Domain.Architecture Architecture = new ArchLoader()
        .LoadAssemblies(
            PresentationAssembly,
            CoreAssembly,
            DomainAssembly,
            ContentAssembly,
            ContentEditorAssembly,
            ScriptApiAssembly,
            ScriptingAssembly,
            InfrastructureAssembly)
        .Build();
}

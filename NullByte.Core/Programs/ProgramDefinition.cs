namespace NullByte.Core.Programs;

/// <summary>The broad gameplay role of a program, independent of how it is activated.</summary>
public enum ProgramCategory
{
    FeatureUnlock,
    ServerOperation,
    Monitoring
}

/// <summary>A static definition of a program that can be acquired by the player.</summary>
public sealed record ProgramDefinition(string Id, string Name, string Description, double Price, ProgramCategory Category);

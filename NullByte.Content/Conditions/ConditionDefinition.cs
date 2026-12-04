using System.Text.Json.Serialization;

namespace NullByte.Content.Conditions;

/// <summary>
/// Base type for declarative conditions used by authored content.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(AllOfConditionDefinition), "allOf")]
[JsonDerivedType(typeof(AnyOfConditionDefinition), "anyOf")]
[JsonDerivedType(typeof(NotConditionDefinition), "not")]
[JsonDerivedType(typeof(CapabilityAvailableConditionDefinition), "capabilityAvailable")]
[JsonDerivedType(typeof(MilestoneCompletedConditionDefinition), "milestoneCompleted")]
public abstract record ConditionDefinition;

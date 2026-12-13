namespace NullByte.ScriptApi;

/// <summary>
/// Declares the static RAM cost (in GB) of an <see cref="IScriptApi"/> method or property.
/// The scripting compiler sums the costs of the distinct API members a script
/// uses (plus a base cost) to obtain the script's static RAM requirement.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, AllowMultiple = false)]
public sealed class RamCostAttribute(double cost) : Attribute
{
    /// <summary>The RAM cost of the annotated method, in GB.</summary>
    public double Cost { get; } = cost;
}

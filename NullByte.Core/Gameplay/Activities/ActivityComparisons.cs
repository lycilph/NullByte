using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

internal static class ActivityComparisons
{
    public static bool SkillsEqual(
        ImmutableDictionary<string, double>? left,
        ImmutableDictionary<string, double>? right)
    {
        if (ReferenceEquals(left, right))
            return true;
        if (left is null || right is null)
            return false;
        return left.Count == right.Count &&
               left.All(pair => right.TryGetValue(pair.Key, out var value) && value.Equals(pair.Value));
    }
}

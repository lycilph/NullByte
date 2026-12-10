using System.Collections.Immutable;
using NullByte.Core.GameRuntime.Queries;

namespace NullByte.Presentation.ViewModels.Workspace.Activities;

internal static class ActivityText
{
    public static string Skills(ImmutableArray<SkillValueView> values, string format) =>
        string.Join(", ", values.Select(item => $"{item.Skill} {item.Value.ToString(format)}"));

    public static string Duration(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) return "";
        var total = (long)Math.Ceiling(seconds);
        if (total < 60) return $"{total}s";
        if (total < 3600) return $"{total / 60}m {total % 60}s";
        return $"{total / 3600}h {total % 3600 / 60}m";
    }
}

using NullByte.Core.Gameplay.Operations;

namespace NullByte.Core.Runtime;

internal static class OperationNames
{
    public static string Get(OperationType type) => type switch
    {
        OperationType.Hack => "hack",
        OperationType.Grow => "grow",
        OperationType.Weaken => "weaken",
        OperationType.Backdoor => "backdoor",
        OperationType.Analyze => "analyze",
        OperationType.Sleep => "sleep",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown operation type.")
    };
}

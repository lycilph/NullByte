using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;

namespace NullByte.ViewModels.Startup;

public partial class StartupViewModel : ObservableObject
{
    private const int dotColumn = 42;

    private static readonly string[] startupSteps =
    [
        "booting rig ",
        "establishing tunnel ",
        "Memory map verified ",
        "Runtime environment linked ",
        "Network interface initialized ",
        "Security subsystem loaded ",
        "Command interpreter standing by ",
        "Terminal session prepared "
    ];

    [ObservableProperty]
    public partial string CurrentStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsSystemReady { get; set; }

    [ObservableProperty]
    public partial bool IsComplete { get; set; }

    public ObservableCollection<string> CompletedMessages { get; } = [];

    public async Task RunAsync(
        Func<TimeSpan, Task>? delay = null,
        Func<int>? nextDelayMilliseconds = null)
    {
        delay ??= Task.Delay;
        nextDelayMilliseconds ??= () => Random.Shared.Next(20, 70);

        foreach (var step in startupSteps)
        {
            var dotCount = dotColumn - step.Length;
            CurrentStatus = step;

            for (var visibleDotCount = 1; visibleDotCount <= dotCount; visibleDotCount++)
            {
                await delay(TimeSpan.FromMilliseconds(nextDelayMilliseconds()));
                CurrentStatus = $"{step}{new string('.', visibleDotCount)}";
            }

            CompletedMessages.Add(
                $"{step}{new string('.', dotCount)} [ OK ]");
            CurrentStatus = string.Empty;
        }

        CompletedMessages.Add("");

        IsSystemReady = true;
        CurrentStatus = "SYSTEM READY";
        await delay(TimeSpan.FromMilliseconds(2000));
        IsComplete = true;
    }
}

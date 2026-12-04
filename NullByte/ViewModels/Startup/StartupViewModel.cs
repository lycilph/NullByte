using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels.Startup;

public partial class StartupViewModel : ObservableObject
{
    private const int DotColumn = 42;

    private static readonly string[] StartupSteps =
    [
        "booting rig",
        "establishing tunnel",
        "wiping fingerprints",
        "loading contacts"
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
        nextDelayMilliseconds ??= () => Random.Shared.Next(40, 110);

        foreach (var step in StartupSteps)
        {
            var dotCount = DotColumn - step.Length;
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

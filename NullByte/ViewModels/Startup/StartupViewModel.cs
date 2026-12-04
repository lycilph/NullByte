using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels.Startup;

public partial class StartupViewModel : ObservableObject
{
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
    public partial bool IsComplete { get; set; }

    public ObservableCollection<string> CompletedMessages { get; } = [];

    public async Task RunAsync(
        Func<TimeSpan, Task>? delay = null,
        Func<int>? nextDelayMilliseconds = null)
    {
        delay ??= Task.Delay;
        nextDelayMilliseconds ??= () => Random.Shared.Next(80, 221);

        foreach (var step in StartupSteps)
        {
            CurrentStatus = step;

            for (var dotCount = 1; dotCount <= 3; dotCount++)
            {
                await delay(TimeSpan.FromMilliseconds(nextDelayMilliseconds()));
                CurrentStatus = $"{step}{new string('.', dotCount)}";
            }

            CompletedMessages.Add($"{step}... [ OK ]");
            CurrentStatus = string.Empty;
        }

        CurrentStatus = "[ OK ] SYSTEM READY";
        await delay(TimeSpan.FromMilliseconds(2000));
        IsComplete = true;
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using System.Globalization;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation projection of the active game session's headline statistics.
/// </summary>
public partial class StatsViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string MoneyDisplay { get; set; } = "$0";

    [ObservableProperty]
    public partial int ServerCount { get; set; }

    [ObservableProperty]
    public partial string ElapsedTimeDisplay { get; set; } = "00:00:00";
}
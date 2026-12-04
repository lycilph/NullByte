using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameSessions;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation projection of the active game session's headline statistics.
/// </summary>
public partial class StatsViewModel(IGameSession gameSession) : ObservableObject
{
    [ObservableProperty]
    public partial string MoneyDisplay { get; set; } = "$0";

    [ObservableProperty]
    public partial int ServerCount { get; set; }

    /// <summary>
    /// Loads the latest session snapshot for display in the workspace.
    /// </summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await gameSession.GetSnapshotAsync(cancellationToken);
        MoneyDisplay = $"${snapshot.PlayerMoney.ToString("#,0.##", CultureInfo.InvariantCulture)}";
        ServerCount = snapshot.ServerCount;
    }
}

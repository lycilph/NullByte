using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Persistence;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Debug-only presentation controls for exercising local game save and restore.
/// </summary>
public partial class DeveloperToolsViewModel(GameSaveService gameSaveService) : ObservableObject
{
    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "No save or load operation has been run.";

    [ObservableProperty]
    public partial string SnapshotDetails { get; set; } = "No save snapshot available.";

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy)
            return;

        IsBusy = true;
        StatusMessage = "Saving game…";

        try
        {
            var snapshot = await gameSaveService.SaveAsync();
            SnapshotDetails = FormatSnapshot(snapshot);
            StatusMessage = "Save completed.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Save failed: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (IsBusy)
            return;

        IsBusy = true;
        StatusMessage = "Loading game…";

        try
        {
            var snapshot = await gameSaveService.LoadAsync();
            SnapshotDetails = FormatSnapshot(snapshot);
            StatusMessage = "Load completed.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Load failed: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string FormatSnapshot(GameSaveSnapshot snapshot)
    {
        var elapsed = snapshot.ElapsedGameTime;

        return string.Join(
            Environment.NewLine,
            $"Created: {snapshot.CreatedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)}",
            $"Elapsed game time: {(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}",
            $"Speed: {snapshot.SpeedMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x",
            $"Money: ${snapshot.PlayerMoney.ToString("#,0.##", CultureInfo.InvariantCulture)}",
            $"Servers: {snapshot.Servers.Length:N0}",
            $"Connections: {snapshot.Connections.Length:N0}");
    }
}

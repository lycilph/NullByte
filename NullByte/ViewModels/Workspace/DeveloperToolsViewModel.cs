using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Content;
using NullByte.Core.Persistence;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Debug-only presentation controls for exercising save/restore and authored-content loading.
/// </summary>
public partial class DeveloperToolsViewModel(
    GameSaveService gameSaveService,
    IAuthoredContentLoader authoredContentLoader) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    public partial bool IsBusy { get; set; }

    public bool IsNotBusy => !IsBusy;

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "No save or load operation has been run.";

    [ObservableProperty]
    public partial string SnapshotDetails { get; set; } = "No save snapshot available.";

    [ObservableProperty]
    public partial string ContentStatusMessage { get; set; } = "No content load operation has been run.";

    [ObservableProperty]
    public partial string ContentDetails { get; set; } = "No authored content loaded.";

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

    [RelayCommand]
    private async Task LoadContentAsync()
    {
        if (IsBusy)
            return;

        IsBusy = true;
        ContentStatusMessage = "Loading authored content…";

        try
        {
            var result = await authoredContentLoader.LoadAndValidateAsync();
            ContentDetails = FormatContent(result);
            ContentStatusMessage = result.IsSuccess
                ? "Content load completed. The active game session was not changed."
                : $"Content load failed with {result.Diagnostics.Count} diagnostic(s).";
        }
        catch (Exception exception)
        {
            ContentDetails = exception.ToString();
            ContentStatusMessage = $"Content load failed: {exception.Message}";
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

    private static string FormatContent(AuthoredContentLoadResult result) =>
        string.Join(
            Environment.NewLine,
            $"Content directory: {result.ContentDirectory}",
            $"Content ID: {result.ContentId ?? "Unavailable"}",
            $"Content version: {result.ContentVersion ?? "Unavailable"}",
            $"Servers: {result.ServerCount:N0}",
            $"Connections: {result.ConnectionCount:N0}",
            $"Capabilities: {result.CapabilityCount:N0}",
            $"Systems: {result.SystemCount:N0}",
            $"Milestones: {result.MilestoneCount:N0}",
            $"Programs: {result.ProgramCount:N0}",
            string.Join(
                Environment.NewLine + Environment.NewLine,
                result.Diagnostics.Select(diagnostic =>
                    $"[{diagnostic.Code}] {diagnostic.File} ({diagnostic.Path}){Environment.NewLine}{diagnostic.Message}")));
}

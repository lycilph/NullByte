using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Persistence;
using NullByte.Infrastructure.Content;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Debug-only presentation controls for exercising save/restore and authored-content loading.
/// </summary>
public partial class DeveloperToolsViewModel(
    GameSaveService gameSaveService,
    GameContentLoader gameContentLoader) : ObservableObject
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
            var content = await gameContentLoader.LoadAsync();
            ContentDetails = FormatContent(content, gameContentLoader.ContentDirectory);
            ContentStatusMessage = "Content load completed. The active game session was not changed.";
        }
        catch (ContentLoadException exception)
        {
            ContentDetails = FormatDiagnostics(exception);
            ContentStatusMessage = $"Content load failed with {exception.Diagnostics.Count} diagnostic(s).";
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

    private static string FormatContent(LoadedGameContent content, string contentDirectory) =>
        string.Join(
            Environment.NewLine,
            $"Content directory: {contentDirectory}",
            $"Servers: {content.Network.Servers.Count:N0}",
            $"Connections: {content.Network.Connections.Count:N0}",
            $"Capabilities: {content.Progression.Capabilities?.Count ?? 0:N0}",
            $"Systems: {content.Progression.Systems?.Count ?? 0:N0}",
            $"Milestones: {content.Progression.Milestones?.Count ?? 0:N0}",
            $"Programs: {content.Progression.Programs?.Count ?? 0:N0}");

    private static string FormatDiagnostics(ContentLoadException exception) =>
        string.Join(
            Environment.NewLine + Environment.NewLine,
            exception.Diagnostics.Select(diagnostic =>
                $"[{diagnostic.Code}] {diagnostic.File} ({diagnostic.Path}){Environment.NewLine}{diagnostic.Message}"));
}

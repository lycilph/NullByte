using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Core.Integrations;
using NullByte.Core.Persistence.Contracts;
using NullByte.Presentation.Navigation;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Workspace;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;

namespace NullByte.ViewModels.Settings;

public partial class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly IThemeService themeService;
    private readonly ISettingsStore settingsStore;
    private readonly INavigationService navigation;
    private readonly IGameSession session;
    private readonly IGameSaveCoordinator saveCoordinator;
    private readonly IAutosaveControl autosaveService;
    private readonly IUserDialogService dialogs;
    private readonly IExternalIntegrationHost integrationHost;
    private readonly IVsCodeLauncher vsCodeLauncher;
    private bool isInitializing = true;
    private bool isApplyingSessionSpeed;
    private int isDisposed;

    public SettingsViewModel(
        IThemeService themeService,
        ISettingsStore settingsStore,
        INavigationService navigation,
        IGameSession session,
        IGameSaveCoordinator saveCoordinator,
        IAutosaveControl autosaveService,
        IUserDialogService dialogs,
        IExternalIntegrationHost integrationHost,
        IVsCodeLauncher vsCodeLauncher)
    {
        this.themeService = themeService;
        this.settingsStore = settingsStore;
        this.navigation = navigation;
        this.session = session;
        this.saveCoordinator = saveCoordinator;
        this.autosaveService = autosaveService;
        this.dialogs = dialogs;
        this.integrationHost = integrationHost;
        this.vsCodeLauncher = vsCodeLauncher;

        var settings = settingsStore.Load();
        ShowStartupAnimation = settings.ShowStartupAnimation;
        EnablePeriodicAutosave = settings.EnablePeriodicAutosave;
        SaveAndRestoreOnStartupShutdown = settings.SaveAndRestoreOnStartupShutdown;
        StartExternalIntegrationOnStartup = settings.StartExternalIntegrationOnStartup;
        SelectedTheme = themeService.CurrentTheme;
        GameSpeedIndex = GetGameSpeedIndex(session.Current.Clock.SpeedMultiplier);
        isInitializing = false;

        session.Changed += OnSessionChanged;
        autosaveService.StatusChanged += OnAutosaveStatusChanged;
        integrationHost.StatusChanged += OnIntegrationStatusChanged;
        RefreshIntegrationStatus();
        _ = RefreshSaveSlotsAsync();
    }

    public IReadOnlyList<AppTheme> ThemeOptions { get; } = Enum.GetValues<AppTheme>();

    public IReadOnlyList<string> GameSpeedLabels { get; } =
        ["0×", "¼×", "½×", "1×", "2×", "4×", "8×", "16×"];

    public ObservableCollection<GameSaveSlotInfo> SaveSlots { get; } = [];

    [ObservableProperty]
    public partial AppTheme SelectedTheme { get; set; }

    [ObservableProperty]
    public partial bool ShowStartupAnimation { get; set; }

    [ObservableProperty]
    public partial bool EnablePeriodicAutosave { get; set; }

    [ObservableProperty]
    public partial bool SaveAndRestoreOnStartupShutdown { get; set; }

    [ObservableProperty]
    public partial int GameSpeedIndex { get; set; }

    [ObservableProperty]
    public partial string SaveSlotName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial GameSaveSlotInfo? SelectedSaveSlot { get; set; }

    [ObservableProperty]
    public partial bool IsSaveOperationInProgress { get; set; }

    [ObservableProperty]
    public partial string SaveStatusMessage { get; set; } = string.Empty;

    public string CurrentGameSpeed => GameSpeedLabels[GameSpeedIndex];

    [ObservableProperty]
    public partial string IntegrationStatusText { get; set; } = "Stopped";

    [ObservableProperty]
    public partial bool StartExternalIntegrationOnStartup { get; set; }

    public bool CanStartIntegration => integrationHost.Status.State is IntegrationHostState.Stopped or IntegrationHostState.Faulted;
    public bool CanStopIntegration => integrationHost.Status.State == IntegrationHostState.Running;
    public bool CanRestartIntegration => integrationHost.Status.State == IntegrationHostState.Running;
    public bool CanLaunchVsCode => integrationHost.Status.State == IntegrationHostState.Running;

    [RelayCommand(CanExecute = nameof(CanStartIntegration))]
    private async Task StartIntegrationAsync() => await RunIntegrationOperationAsync(integrationHost.StartAsync);

    [RelayCommand(CanExecute = nameof(CanStopIntegration))]
    private async Task StopIntegrationAsync() => await RunIntegrationOperationAsync(integrationHost.StopAsync);

    [RelayCommand(CanExecute = nameof(CanRestartIntegration))]
    private async Task RestartIntegrationAsync() => await RunIntegrationOperationAsync(integrationHost.RestartAsync);

    [RelayCommand(CanExecute = nameof(CanLaunchVsCode))]
    private async Task LaunchVsCodeAsync()
    {
        try
        {
            vsCodeLauncher.Launch();
        }
        catch (Exception exception)
        {
            Trace.TraceError("Launching VS Code failed: {0}", exception);
            await dialogs.ShowErrorAsync("Launch VS Code", exception.Message);
        }
    }

    private async Task RunIntegrationOperationAsync(Func<CancellationToken, Task> operation)
    {
        try
        {
            await operation(CancellationToken.None);
        }
        catch (Exception exception)
        {
            Trace.TraceError("External integration lifecycle operation failed: {0}", exception);
            IntegrationStatusText = $"Error: {exception.Message}";
        }
        finally
        {
            RefreshIntegrationStatus();
        }
    }

    private void RefreshIntegrationStatus()
    {
        var current = integrationHost.Status;
        IntegrationStatusText = current.State switch
        {
            IntegrationHostState.Stopped => "Stopped",
            IntegrationHostState.Starting => "Starting…",
            IntegrationHostState.Running => $"Running at {current.Endpoint}",
            IntegrationHostState.Stopping => "Stopping…",
            IntegrationHostState.Faulted => $"Failed to start: {current.FailureMessage}",
            _ => current.State.ToString()
        };
        StartIntegrationCommand.NotifyCanExecuteChanged();
        StopIntegrationCommand.NotifyCanExecuteChanged();
        RestartIntegrationCommand.NotifyCanExecuteChanged();
        LaunchVsCodeCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanStartIntegration));
        OnPropertyChanged(nameof(CanStopIntegration));
        OnPropertyChanged(nameof(CanRestartIntegration));
        OnPropertyChanged(nameof(CanLaunchVsCode));
    }

    private void OnIntegrationStatusChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            RefreshIntegrationStatus();
        else
            dispatcher.BeginInvoke(RefreshIntegrationStatus);
    }

    public string AutosaveStatus
    {
        get
        {
            if (autosaveService.IsSaving)
                return "Autosaving…";
            if (!string.IsNullOrWhiteSpace(autosaveService.LastError))
                return $"Last autosave failed: {autosaveService.LastError}";
            return autosaveService.LastAutosaveAt is { } savedAt
                ? $"Last autosave: {savedAt.ToLocalTime():g}"
                : "No autosave has completed yet";
        }
    }

    public bool CanSaveManualSave => !string.IsNullOrWhiteSpace(SaveSlotName) && !IsSaveOperationInProgress;

    public bool CanLoadSelectedSave => SelectedSaveSlot is not null && !IsSaveOperationInProgress;

    public bool CanDeleteSelectedSave =>
        SelectedSaveSlot is { IsAutosave: false } && !IsSaveOperationInProgress;

    public bool CanRefreshSaveSlots => !IsSaveOperationInProgress;

    public bool CanStartNewGame => !IsSaveOperationInProgress;

    [RelayCommand]
    private void ShowWorkspace()
    {
        Dispose();
        navigation.NavigateTo<WorkspaceViewModel>();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0)
            return;

        session.Changed -= OnSessionChanged;
        autosaveService.StatusChanged -= OnAutosaveStatusChanged;
        integrationHost.StatusChanged -= OnIntegrationStatusChanged;
    }

    [RelayCommand(CanExecute = nameof(CanSaveManualSave))]
    private async Task SaveGameAsync()
    {
        var name = SaveSlotName.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return;

        await RunSaveOperationAsync(async () =>
        {
            var existingSlots = await saveCoordinator.ListAsync();
            var existingSlot = existingSlots.FirstOrDefault(slot =>
                string.Equals(slot.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existingSlot is not null &&
                !await dialogs.ConfirmAsync(
                    "Overwrite save",
                    $"A save named “{name}” already exists. Overwrite it? The previous version will be kept as a backup."))
            {
                return;
            }

            await saveCoordinator.SaveAsync(name);
            SaveStatusMessage = $"Saved “{name}”.";
            SaveSlotName = string.Empty;
            await RefreshSaveSlotsAsync();
        });
    }

    [RelayCommand(CanExecute = nameof(CanStartNewGame))]
    private async Task StartNewGameAsync()
    {
        var mode = await dialogs.SelectNewGameModeAsync(
            "Start new game",
            "Your current game progress and autosave will be replaced. Manual save slots will be kept.");
        if (mode is null)
            return;

        await RunSaveOperationAsync(async () =>
        {
            await saveCoordinator.StartNewGameAsync(mode.Value);
            SaveStatusMessage = $"Started a new {mode.Value} game.";
            SaveSlotName = string.Empty;
            SelectedSaveSlot = null;
            await RefreshSaveSlotsAsync();
        });
    }

    [RelayCommand]
    private async Task LoadSelectedSaveAsync()
    {
        var selected = SelectedSaveSlot;
        if (selected is null)
            return;

        if (!await dialogs.ConfirmAsync(
            "Load save",
            $"Load “{selected.Name}”? The current game session will be replaced."))
        {
            return;
        }

        await RunSaveOperationAsync(async () =>
        {
            await saveCoordinator.LoadAsync(selected.Name);
            SaveStatusMessage = $"Loaded “{selected.Name}”.";
            await RefreshSaveSlotsAsync();
        });
    }

    [RelayCommand]
    private async Task DeleteSelectedSaveAsync()
    {
        var selected = SelectedSaveSlot;
        if (selected is null || selected.IsAutosave)
            return;

        if (!await dialogs.ConfirmAsync("Delete save", $"Permanently delete “{selected.Name}”?"))
            return;

        await RunSaveOperationAsync(async () =>
        {
            await saveCoordinator.DeleteAsync(selected.Name);
            SaveStatusMessage = $"Deleted “{selected.Name}”.";
            await RefreshSaveSlotsAsync();
        });
    }

    [RelayCommand(CanExecute = nameof(CanRefreshSaveSlots))]
    private Task RefreshSaveSlots() => RunSaveOperationAsync(async () =>
    {
        if (await RefreshSaveSlotsAsync())
            SaveStatusMessage = "Save list refreshed.";
    }, showErrors: false);

    partial void OnSelectedThemeChanged(AppTheme value)
    {
        if (isInitializing)
            return;

        themeService.Apply(value);
        SaveSettings();
    }

    partial void OnShowStartupAnimationChanged(bool value)
    {
        if (!isInitializing)
            SaveSettings();
    }

    partial void OnEnablePeriodicAutosaveChanged(bool value)
    {
        if (isInitializing)
            return;

        SaveSettings();
        ApplyAutosaveSettings();
    }

    partial void OnSaveAndRestoreOnStartupShutdownChanged(bool value)
    {
        if (isInitializing)
            return;

        SaveSettings();
        ApplyAutosaveSettings();
    }

    partial void OnStartExternalIntegrationOnStartupChanged(bool value)
    {
        if (!isInitializing)
            SaveSettings();
    }

    partial void OnGameSpeedIndexChanged(int value)
    {
        if (value < 0 || value >= GameSpeedOptions.Multipliers.Count)
            return;

        OnPropertyChanged(nameof(CurrentGameSpeed));

        if (isInitializing || isApplyingSessionSpeed)
            return;

        session.Current.Clock.SetSpeedMultiplier(GameSpeedOptions.Multipliers[value]);
        SaveSettings(includeGameSpeedPreference: true);
    }

    partial void OnSaveSlotNameChanged(string value)
    {
        SaveGameCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanSaveManualSave));
    }

    partial void OnSelectedSaveSlotChanged(GameSaveSlotInfo? value)
    {
        LoadSelectedSaveCommand.NotifyCanExecuteChanged();
        DeleteSelectedSaveCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanLoadSelectedSave));
        OnPropertyChanged(nameof(CanDeleteSelectedSave));
    }

    partial void OnIsSaveOperationInProgressChanged(bool value)
    {
        LoadSelectedSaveCommand.NotifyCanExecuteChanged();
        DeleteSelectedSaveCommand.NotifyCanExecuteChanged();
        SaveGameCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanSaveManualSave));
        RefreshSaveSlotsCommand.NotifyCanExecuteChanged();
        StartNewGameCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanRefreshSaveSlots));
        OnPropertyChanged(nameof(CanStartNewGame));
        OnPropertyChanged(nameof(CanLoadSelectedSave));
        OnPropertyChanged(nameof(CanDeleteSelectedSave));
    }

    private async Task RunSaveOperationAsync(Func<Task> operation, bool showErrors = true)
    {
        if (IsSaveOperationInProgress)
            return;

        IsSaveOperationInProgress = true;
        SaveStatusMessage = "Working…";
        try
        {
            await operation();
        }
        catch (Exception exception)
        {
            Trace.TraceError("Game save operation failed: {0}", exception);
            SaveStatusMessage = exception.Message;
            if (showErrors)
                await dialogs.ShowErrorAsync("Save operation failed", exception.Message);
        }
        finally
        {
            if (SaveStatusMessage == "Working…")
                SaveStatusMessage = string.Empty;

            IsSaveOperationInProgress = false;
            OnPropertyChanged(nameof(AutosaveStatus));
        }
    }

    private async Task<bool> RefreshSaveSlotsAsync()
    {
        try
        {
            var selectedName = SelectedSaveSlot?.Name;
            var slots = await saveCoordinator.ListAsync();
            SaveSlots.Clear();
            foreach (var slot in slots)
                SaveSlots.Add(slot);

            SelectedSaveSlot = selectedName is null
                ? null
                : SaveSlots.FirstOrDefault(slot => string.Equals(slot.Name, selectedName, StringComparison.OrdinalIgnoreCase));
            return true;
        }
        catch (Exception exception)
        {
            Trace.TraceError("Could not list game saves: {0}", exception);
            SaveStatusMessage = exception.Message;
            return false;
        }
    }

    private void OnSessionChanged(IGame game)
    {
        var dispatcher = Application.Current?.Dispatcher;
        void UpdateSpeed()
        {
            isApplyingSessionSpeed = true;
            try
            {
                GameSpeedIndex = GetGameSpeedIndex(game.Clock.SpeedMultiplier);
            }
            finally
            {
                isApplyingSessionSpeed = false;
            }
        }

        if (dispatcher is null || dispatcher.CheckAccess())
            UpdateSpeed();
        else
            dispatcher.BeginInvoke(UpdateSpeed);
    }

    private void OnAutosaveStatusChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        void RefreshStatus() => OnPropertyChanged(nameof(AutosaveStatus));

        if (dispatcher is null || dispatcher.CheckAccess())
            RefreshStatus();
        else
            dispatcher.BeginInvoke(RefreshStatus);
    }

    private static int GetGameSpeedIndex(double multiplier)
    {
        for (var index = 0; index < GameSpeedOptions.Multipliers.Count; index++)
        {
            if (Math.Abs(GameSpeedOptions.Multipliers[index] - multiplier) < 0.000001)
                return index;
        }

        return 3;
    }

    private void ApplyAutosaveSettings() =>
        autosaveService.Configure(EnablePeriodicAutosave, SaveAndRestoreOnStartupShutdown);

    private void SaveSettings(bool includeGameSpeedPreference = false)
    {
        try
        {
            var settings = settingsStore.Load();
            settings.Theme = SelectedTheme;
            settings.ShowStartupAnimation = ShowStartupAnimation;
            settings.EnablePeriodicAutosave = EnablePeriodicAutosave;
            settings.SaveAndRestoreOnStartupShutdown = SaveAndRestoreOnStartupShutdown;
            settings.StartExternalIntegrationOnStartup = StartExternalIntegrationOnStartup;
            if (includeGameSpeedPreference)
                settings.GameSpeedMultiplier = GameSpeedOptions.Multipliers[GameSpeedIndex];
            settingsStore.Save(settings);
        }
        catch (Exception exception)
        {
            Trace.TraceError("Could not save application settings: {0}", exception);
        }
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Projection;
using NullByte.Presentation.Settings;

namespace NullByte.Presentation.ViewModels;

public sealed partial class EnhancedSettingsViewModel : ObservableObject, IDisposable
{
    private readonly IInterfaceSelection selection;
    private readonly ISettingsService? settings;
    private readonly INewGameService? newGames;
    private readonly IGame? game;
    private readonly ViewProjection? modeProjection;
    private GameMode? pendingNewGameMode;
    private int disposed;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CurrentModeDisplay { get; set; } = "Tutorial";

    [ObservableProperty]
    public partial string NewGameStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsConfirmingNewGame { get; set; }

    [ObservableProperty]
    public partial string NewGameConfirmPrompt { get; set; } = string.Empty;

    public EnhancedSettingsViewModel(
        IInterfaceSelection selection,
        ISettingsService? settings = null,
        INewGameService? newGames = null,
        IGame? game = null,
        IDispatcher? dispatcher = null)
    {
        ArgumentNullException.ThrowIfNull(selection);
        this.selection = selection;
        this.settings = settings;
        this.newGames = newGames;
        this.game = game;
        selection.Changed += OnSelectionChanged;
        if (game is not null)
        {
            CurrentModeDisplay = ModeDisplay(game.Current.Mode);
            if (dispatcher is not null)
            {
                modeProjection = ViewProjection.Bind(
                    game,
                    dispatcher,
                    static view => view.Mode,
                    mode => CurrentModeDisplay = ModeDisplay(mode));
            }
        }
    }

    public bool IsClassicSelected => selection.EffectiveInterface == InterfaceKind.Classic;

    public bool IsEnhancedSelected => selection.EffectiveInterface == InterfaceKind.Enhanced;

    public bool IsEnhancedUnlocked => selection.IsEnhancedUnlocked;

    public bool AutosaveEnabled => settings?.AutosaveEnabled == true;

    public bool SaveOnCloseAndLoadOnStart => settings?.SaveOnCloseAndLoadOnStart == true;

    public bool SkipStartupAnimation => settings?.SkipStartupAnimation == true;

    public bool CanEditAutosave => !IsBusy && settings is not null;

    public bool CanEditStartup => !IsBusy && settings is not null;

    public bool CanRequestNewGame => !IsBusy && newGames is not null && !IsConfirmingNewGame;

    public bool CanConfirmNewGame => !IsBusy && IsConfirmingNewGame && pendingNewGameMode is not null;

    public bool CanCancelNewGame => !IsBusy && IsConfirmingNewGame;

    public bool CanOpenSettings => !IsBusy;

    public string EnhancedLockHint => IsEnhancedUnlocked
        ? string.Empty
        : "Requires the Kestrel-IX cyberdeck to unlock the Enhanced interface.";

    public bool CanSelectClassic => !IsBusy && !IsClassicSelected;

    public bool CanSelectEnhanced => !IsBusy && IsEnhancedUnlocked && !IsEnhancedSelected;

    public bool IsClassicOptionEnabled => !IsBusy;

    public bool IsEnhancedOptionEnabled => !IsBusy && IsEnhancedUnlocked;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        selection.Changed -= OnSelectionChanged;
        modeProjection?.Dispose();
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsClassicOptionEnabled));
        OnPropertyChanged(nameof(IsEnhancedOptionEnabled));
        OnPropertyChanged(nameof(CanEditStartup));
        RefreshCommands();
    }

    partial void OnIsConfirmingNewGameChanged(bool value) => RefreshCommands();

    [RelayCommand(CanExecute = nameof(CanSelectClassic))]
    private Task SelectClassicAsync() => SelectAsync(InterfaceKind.Classic);

    [RelayCommand(CanExecute = nameof(CanSelectEnhanced))]
    private Task SelectEnhancedAsync() => SelectAsync(InterfaceKind.Enhanced);

    [RelayCommand(CanExecute = nameof(CanEditAutosave))]
    private Task ToggleAutosaveAsync() =>
        settings is null
            ? Task.CompletedTask
            : SetAutosaveAsync(() => settings.SetAutosaveEnabledAsync(!settings.AutosaveEnabled));

    [RelayCommand(CanExecute = nameof(CanEditAutosave))]
    private Task ToggleSaveOnCloseAndLoadOnStartAsync() =>
        settings is null
            ? Task.CompletedTask
            : SetAutosaveAsync(() => settings.SetSaveOnCloseAndLoadOnStartAsync(!settings.SaveOnCloseAndLoadOnStart));

    [RelayCommand(CanExecute = nameof(CanEditStartup))]
    private Task ToggleSkipStartupAnimationAsync() =>
        settings is null
            ? Task.CompletedTask
            : SetStartupAsync(() => settings.SetSkipStartupAnimationAsync(!settings.SkipStartupAnimation));

    [RelayCommand(CanExecute = nameof(CanRequestNewGame))]
    private void RequestNewTutorialGame() => RequestNewGame(GameMode.Tutorial);

    [RelayCommand(CanExecute = nameof(CanRequestNewGame))]
    private void RequestNewFreeplayGame() => RequestNewGame(GameMode.Freeplay);

    [RelayCommand(CanExecute = nameof(CanConfirmNewGame))]
    private async Task ConfirmNewGameAsync()
    {
        if (IsBusy || pendingNewGameMode is not { } mode || newGames is null)
            return;

        IsBusy = true;
        Status = string.Empty;
        NewGameStatus = string.Empty;
        try
        {
            var result = await newGames.StartNewGameAsync(mode);
            if (!result.IsSuccess)
            {
                Status = $"Unable to start a new {ModeDisplay(mode)} game: {result.Message ?? "unknown error"}";
            }
            else
            {
                NewGameStatus = $"Started a new {ModeDisplay(mode)} game.";
            }
        }
        catch (Exception exception)
        {
            Status = $"Unable to start a new {ModeDisplay(mode)} game: {exception.Message}";
        }
        finally
        {
            IsConfirmingNewGame = false;
            pendingNewGameMode = null;
            NewGameConfirmPrompt = string.Empty;
            IsBusy = false;
            RefreshCommands();
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancelNewGame))]
    private void CancelNewGame()
    {
        if (IsBusy)
            return;
        IsConfirmingNewGame = false;
        pendingNewGameMode = null;
        NewGameConfirmPrompt = string.Empty;
        RefreshCommands();
    }

    private void RequestNewGame(GameMode mode)
    {
        if (IsBusy || newGames is null)
            return;
        pendingNewGameMode = mode;
        NewGameConfirmPrompt =
            $"Start a new {ModeDisplay(mode)} game? Unsaved progress is lost and the autosave will be overwritten.";
        IsConfirmingNewGame = true;
        NewGameStatus = string.Empty;
        RefreshCommands();
    }

    private static string ModeDisplay(GameMode mode) =>
        mode == GameMode.Freeplay ? "Freeplay" : "Tutorial";

    private Task SetAutosaveAsync(Func<Task> set) => SetSettingAsync(set, "autosave settings");

    private Task SetStartupAsync(Func<Task> set) => SetSettingAsync(set, "startup settings");

    private async Task SetSettingAsync(Func<Task> set, string settingLabel)
    {
        if (IsBusy || settings is null)
            return;

        IsBusy = true;
        Status = string.Empty;
        try
        {
            await set();
        }
        catch (Exception exception)
        {
            Status = $"Unable to save {settingLabel}: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
            RefreshSettings();
        }
    }

    private async Task SelectAsync(InterfaceKind kind)
    {
        if (IsBusy)
            return;

        IsBusy = true;
        Status = string.Empty;
        try
        {
            var result = await selection.SelectAsync(kind);
            if (!result.IsSuccess)
                Status = result.Message ?? "Unable to switch interfaces.";
        }
        catch (Exception exception)
        {
            Status = exception.Message;
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    private void OnSelectionChanged()
    {
        if (Volatile.Read(ref disposed) != 0)
            return;
        Refresh();
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(IsClassicSelected));
        OnPropertyChanged(nameof(IsEnhancedSelected));
        OnPropertyChanged(nameof(IsEnhancedUnlocked));
        OnPropertyChanged(nameof(EnhancedLockHint));
        OnPropertyChanged(nameof(IsClassicOptionEnabled));
        OnPropertyChanged(nameof(IsEnhancedOptionEnabled));
        RefreshCommands();
    }

    private void RefreshSettings()
    {
        OnPropertyChanged(nameof(AutosaveEnabled));
        OnPropertyChanged(nameof(SaveOnCloseAndLoadOnStart));
        OnPropertyChanged(nameof(SkipStartupAnimation));
        RefreshCommands();
    }

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(CanSelectClassic));
        OnPropertyChanged(nameof(CanSelectEnhanced));
        OnPropertyChanged(nameof(CanEditAutosave));
        OnPropertyChanged(nameof(CanEditStartup));
        OnPropertyChanged(nameof(CanRequestNewGame));
        OnPropertyChanged(nameof(CanConfirmNewGame));
        OnPropertyChanged(nameof(CanCancelNewGame));
        SelectClassicCommand.NotifyCanExecuteChanged();
        SelectEnhancedCommand.NotifyCanExecuteChanged();
        ToggleAutosaveCommand.NotifyCanExecuteChanged();
        ToggleSaveOnCloseAndLoadOnStartCommand.NotifyCanExecuteChanged();
        ToggleSkipStartupAnimationCommand.NotifyCanExecuteChanged();
        RequestNewTutorialGameCommand.NotifyCanExecuteChanged();
        RequestNewFreeplayGameCommand.NotifyCanExecuteChanged();
        ConfirmNewGameCommand.NotifyCanExecuteChanged();
        CancelNewGameCommand.NotifyCanExecuteChanged();
    }
}

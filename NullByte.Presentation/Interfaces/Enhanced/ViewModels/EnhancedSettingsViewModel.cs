using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Application.Theme;
using NullByte.Presentation.Shared.Dialogs;
using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels;

public sealed partial class EnhancedSettingsViewModel : ObservableObject, IDisposable
{
    private readonly IInterfaceSelection selection;
    private readonly ISettingsService? settings;
    private readonly INewGameService? newGames;
    private readonly IGame? game;
    private readonly IDialogService? dialogs;
    private readonly ViewProjection? modeProjection;
    private AppTheme selectedTheme;
    private int disposed;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CurrentModeDisplay { get; set; } = "Tutorial";

    [ObservableProperty]
    public partial string NewGameStatus { get; set; } = string.Empty;

    public EnhancedSettingsViewModel(
        IInterfaceSelection selection,
        ISettingsService? settings = null,
        INewGameService? newGames = null,
        IGame? game = null,
        IDispatcher? dispatcher = null,
        IDialogService? dialogs = null)
    {
        ArgumentNullException.ThrowIfNull(selection);
        this.selection = selection;
        this.settings = settings;
        this.newGames = newGames;
        this.game = game;
        this.dialogs = dialogs;
        selectedTheme = settings?.Theme ?? AppTheme.Dark;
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

    public bool IsDarkThemeSelected => selectedTheme == AppTheme.Dark;

    public bool IsLightThemeSelected => selectedTheme == AppTheme.Light;

    public bool AutosaveEnabled => settings?.AutosaveEnabled == true;

    public bool SaveOnCloseAndLoadOnStart => settings?.SaveOnCloseAndLoadOnStart == true;

    public bool SkipStartupAnimation => settings?.SkipStartupAnimation == true;

    public bool CanEditTheme => !IsBusy && settings is not null;

    public bool CanEditAutosave => !IsBusy && settings is not null;

    public bool CanEditStartup => !IsBusy && settings is not null;

    public bool CanStartNewGame => !IsBusy && newGames is not null && dialogs is not null;

    public bool CanOpenSettings => !IsBusy;

    public string EnhancedLockHint => IsEnhancedUnlocked
        ? string.Empty
        : "Requires the Kestrel-IX cyberdeck to unlock the Enhanced interface.";

    public bool CanSelectClassic => !IsBusy && !IsClassicSelected;

    public bool CanSelectEnhanced => !IsBusy && IsEnhancedUnlocked && !IsEnhancedSelected;

    public bool CanSelectDarkTheme => !IsBusy && settings is not null && selectedTheme != AppTheme.Dark;

    public bool CanSelectLightTheme => !IsBusy && settings is not null && selectedTheme != AppTheme.Light;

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
        OnPropertyChanged(nameof(CanEditTheme));
        OnPropertyChanged(nameof(CanEditStartup));
        RefreshCommands();
    }

    [RelayCommand(CanExecute = nameof(CanSelectClassic))]
    private Task SelectClassicAsync() => SelectAsync(InterfaceKind.Classic);

    [RelayCommand(CanExecute = nameof(CanSelectEnhanced))]
    private Task SelectEnhancedAsync() => SelectAsync(InterfaceKind.Enhanced);

    [RelayCommand(CanExecute = nameof(CanSelectDarkTheme))]
    private Task SelectDarkThemeAsync() => SelectThemeAsync(AppTheme.Dark);

    [RelayCommand(CanExecute = nameof(CanSelectLightTheme))]
    private Task SelectLightThemeAsync() => SelectThemeAsync(AppTheme.Light);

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

    [RelayCommand(CanExecute = nameof(CanStartNewGame))]
    private async Task StartNewGameAsync()
    {
        if (IsBusy || newGames is null || dialogs is null)
            return;

        var mode = await dialogs.SelectNewGameModeAsync(
            "Start new game",
            "Your current game progress and autosave will be replaced. Manual save slots will be kept.");
        if (mode is not { } selectedMode)
            return;

        IsBusy = true;
        Status = string.Empty;
        NewGameStatus = string.Empty;
        try
        {
            var result = await newGames.StartNewGameAsync(selectedMode);
            if (!result.IsSuccess)
            {
                Status = $"Unable to start a new {ModeDisplay(selectedMode)} game: {result.Message ?? "unknown error"}";
            }
            else
            {
                NewGameStatus = $"Started a new {ModeDisplay(selectedMode)} game.";
            }
        }
        catch (Exception exception)
        {
            Status = $"Unable to start a new {ModeDisplay(selectedMode)} game: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
            RefreshCommands();
        }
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

    private async Task SelectThemeAsync(AppTheme theme)
    {
        if (IsBusy || settings is null || selectedTheme == theme)
            return;

        IsBusy = true;
        Status = string.Empty;
        try
        {
            await settings.SetThemeAsync(theme);
            selectedTheme = theme;
        }
        catch (Exception exception)
        {
            Status = $"Unable to save theme: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
            RefreshSettings();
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
        OnPropertyChanged(nameof(IsDarkThemeSelected));
        OnPropertyChanged(nameof(IsLightThemeSelected));
        OnPropertyChanged(nameof(AutosaveEnabled));
        OnPropertyChanged(nameof(SaveOnCloseAndLoadOnStart));
        OnPropertyChanged(nameof(SkipStartupAnimation));
        RefreshCommands();
    }

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(CanSelectClassic));
        OnPropertyChanged(nameof(CanSelectEnhanced));
        OnPropertyChanged(nameof(CanSelectDarkTheme));
        OnPropertyChanged(nameof(CanSelectLightTheme));
        OnPropertyChanged(nameof(CanEditTheme));
        OnPropertyChanged(nameof(CanEditAutosave));
        OnPropertyChanged(nameof(CanEditStartup));
        OnPropertyChanged(nameof(CanStartNewGame));
        SelectClassicCommand.NotifyCanExecuteChanged();
        SelectEnhancedCommand.NotifyCanExecuteChanged();
        SelectDarkThemeCommand.NotifyCanExecuteChanged();
        SelectLightThemeCommand.NotifyCanExecuteChanged();
        ToggleAutosaveCommand.NotifyCanExecuteChanged();
        ToggleSaveOnCloseAndLoadOnStartCommand.NotifyCanExecuteChanged();
        ToggleSkipStartupAnimationCommand.NotifyCanExecuteChanged();
        StartNewGameCommand.NotifyCanExecuteChanged();
    }
}

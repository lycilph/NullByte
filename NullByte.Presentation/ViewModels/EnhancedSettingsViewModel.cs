using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Settings;

namespace NullByte.Presentation.ViewModels;

public sealed partial class EnhancedSettingsViewModel : ObservableObject, IDisposable
{
    private readonly IInterfaceSelection selection;
    private readonly IAutosaveSettings? autosave;
    private int disposed;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public EnhancedSettingsViewModel(IInterfaceSelection selection, IAutosaveSettings? autosave = null)
    {
        ArgumentNullException.ThrowIfNull(selection);
        this.selection = selection;
        this.autosave = autosave;
        selection.Changed += OnSelectionChanged;
        if (autosave is not null)
            autosave.Changed += OnAutosaveChanged;
    }

    public bool IsClassicSelected => selection.EffectiveInterface == InterfaceKind.Classic;

    public bool IsEnhancedSelected => selection.EffectiveInterface == InterfaceKind.Enhanced;

    public bool IsEnhancedUnlocked => selection.IsEnhancedUnlocked;

    public bool AutosaveEnabled => autosave?.AutosaveEnabled == true;

    public bool SaveOnCloseAndLoadOnStart => autosave?.SaveOnCloseAndLoadOnStart == true;

    public bool CanEditAutosave => !IsBusy && autosave is not null;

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
        if (autosave is not null)
            autosave.Changed -= OnAutosaveChanged;
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsClassicOptionEnabled));
        OnPropertyChanged(nameof(IsEnhancedOptionEnabled));
        RefreshCommands();
    }

    [RelayCommand(CanExecute = nameof(CanSelectClassic))]
    private Task SelectClassicAsync() => SelectAsync(InterfaceKind.Classic);

    [RelayCommand(CanExecute = nameof(CanSelectEnhanced))]
    private Task SelectEnhancedAsync() => SelectAsync(InterfaceKind.Enhanced);

    [RelayCommand(CanExecute = nameof(CanEditAutosave))]
    private Task ToggleAutosaveAsync() =>
        autosave is null
            ? Task.CompletedTask
            : SetAutosaveAsync(() => autosave.SetAutosaveEnabledAsync(!autosave.AutosaveEnabled));

    [RelayCommand(CanExecute = nameof(CanEditAutosave))]
    private Task ToggleSaveOnCloseAndLoadOnStartAsync() =>
        autosave is null
            ? Task.CompletedTask
            : SetAutosaveAsync(() => autosave.SetSaveOnCloseAndLoadOnStartAsync(!autosave.SaveOnCloseAndLoadOnStart));

    private async Task SetAutosaveAsync(Func<Task<AutosaveSettingsResult>> set)
    {
        if (IsBusy || autosave is null)
            return;

        IsBusy = true;
        Status = string.Empty;
        try
        {
            var result = await set();
            if (!result.IsSuccess)
                Status = result.Message ?? "Unable to save autosave settings.";
        }
        catch (Exception exception)
        {
            Status = exception.Message;
        }
        finally
        {
            IsBusy = false;
            RefreshAutosave();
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

    private void OnAutosaveChanged()
    {
        if (Volatile.Read(ref disposed) != 0)
            return;
        RefreshAutosave();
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

    private void RefreshAutosave()
    {
        OnPropertyChanged(nameof(AutosaveEnabled));
        OnPropertyChanged(nameof(SaveOnCloseAndLoadOnStart));
        RefreshCommands();
    }

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(CanSelectClassic));
        OnPropertyChanged(nameof(CanSelectEnhanced));
        OnPropertyChanged(nameof(CanEditAutosave));
        SelectClassicCommand.NotifyCanExecuteChanged();
        SelectEnhancedCommand.NotifyCanExecuteChanged();
        ToggleAutosaveCommand.NotifyCanExecuteChanged();
        ToggleSaveOnCloseAndLoadOnStartCommand.NotifyCanExecuteChanged();
    }
}

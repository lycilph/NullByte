using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.Navigation;
using NullByte.ViewModels.Settings;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceMenuViewModel : ObservableObject
{
    private readonly INavigationService navigation;

    public WorkspaceMenuViewModel(INavigationService navigation) => this.navigation = navigation;

    public event Action? BotnetRequested;
    public event Action? CloudServersRequested;
    public event Action? DarkWebRequested;
    public event Action? NetworkMapRequested;
    public event Action? FactionsRequested;
    public event Action? AugmentationsRequested;
    public event Action? SystemRequested;
    public event Action? EditorRequested;
    [ObservableProperty] public partial bool CanOpenNetworkMap { get; set; }
    [ObservableProperty] public partial bool CanOpenBotnet { get; set; }
    [ObservableProperty] public partial bool CanOpenCloudServers { get; set; }
    [ObservableProperty] public partial bool CanOpenWork { get; set; }
    [ObservableProperty] public partial bool CanOpenStudy { get; set; }
    [ObservableProperty] public partial bool CanOpenTraining { get; set; }
    [ObservableProperty] public partial bool CanOpenCrime { get; set; }
    [ObservableProperty] public partial bool CanOpenFactions { get; set; }
    [ObservableProperty] public partial bool CanOpenAugmentations { get; set; }

    public void SetAvailableCapabilities(IEnumerable<string> capabilityIds)
    {
        ArgumentNullException.ThrowIfNull(capabilityIds);
        var available = capabilityIds.ToHashSet(StringComparer.Ordinal);
        CanOpenBotnet = available.Contains("botnet.inspect");
        CanOpenCloudServers = available.Contains("cloud.inspect");
        CanOpenWork = available.Contains("activities.work");
        CanOpenStudy = available.Contains("activities.learn");
        CanOpenTraining = available.Contains("activities.learn");
        CanOpenCrime = available.Contains("activities.crime");
        CanOpenFactions = available.Contains("factions.inspect");
        CanOpenAugmentations = available.Contains("augmentations.inspect");
    }
    [ObservableProperty] public partial int PendingDialogueSceneCount { get; set; }
    public event Action<string>? ActivityRequested;

    [RelayCommand]
    private void ShowWorkspace() => navigation.NavigateTo<WorkspaceViewModel>();

    [RelayCommand]
    private void ShowEditor() => EditorRequested?.Invoke();

    [RelayCommand]
    private void ShowSystem() => SystemRequested?.Invoke();

    [RelayCommand]
    private void ShowBotnet() => BotnetRequested?.Invoke();

    [RelayCommand]
    private void ShowCloudServers() => CloudServersRequested?.Invoke();

    [RelayCommand]
    private void ShowDarkWeb() => DarkWebRequested?.Invoke();

    [RelayCommand]
    private void ShowNetworkMap() => NetworkMapRequested?.Invoke();

    [RelayCommand] private void ShowWork() => ActivityRequested?.Invoke("Work");
    [RelayCommand] private void ShowStudy() => ActivityRequested?.Invoke("Study");
    [RelayCommand] private void ShowTraining() => ActivityRequested?.Invoke("Training");
    [RelayCommand] private void ShowCrime() => ActivityRequested?.Invoke("Crime");
    [RelayCommand] private void ShowFactions() => FactionsRequested?.Invoke();
    [RelayCommand] private void ShowAugmentations() => AugmentationsRequested?.Invoke();

    [RelayCommand]
    private void ShowSettings() => navigation.NavigateTo<SettingsViewModel>();
}

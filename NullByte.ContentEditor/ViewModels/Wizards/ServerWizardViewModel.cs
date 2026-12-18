using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NullByte.ContentEditor.ViewModels.Wizards;

/// <summary>Owns the editable state and preview for the server creation workflow.</summary>
public partial class ServerWizardViewModel : ObservableObject
{
    private static readonly string[] StepNames = ["Template", "Identity", "Tuning", "Wiring", "Review"];

    [ObservableProperty] private int currentStep;
    [ObservableProperty] private string template = "Clone harbor";
    [ObservableProperty] private string hostname = "tidelane-exchange";
    [ObservableProperty] private string maxMoney = "625000";
    [ObservableProperty] private string difficulty = "13";
    [ObservableProperty] private string requiredLevel = "26";
    [ObservableProperty] private string ram = "16";
    [ObservableProperty] private string ports = "http, sql, ssh";
    [ObservableProperty] private string requiredPorts = "2";
    [ObservableProperty] private string neighbour = "harbor";

    public IReadOnlyList<string> Templates { get; } = ["Clone harbor", "Standard server", "High-security server"];
    public IReadOnlyList<string> Neighbours { get; } = ["harbor", "joesguns", "ledgerline", "n00dles"];
    public string StepName => StepNames[CurrentStep];
    public string StepStatus => $"Step {CurrentStep + 1} of 5 · {StepName}";
    public bool CanGoPrevious => CurrentStep > 0;
    public bool CanGoNext => CurrentStep < StepNames.Length - 1;
    public string PreviewHostname => string.IsNullOrWhiteSpace(Hostname) ? "(hostname required)" : Hostname.Trim();
    public string PreviewConnection => $"{Neighbour}  ─────▶  {PreviewHostname}";
    public string PreviewDetails => $"Template: {Template}\nMoney: ${MaxMoney}\nDifficulty: {Difficulty}\nRequired level: {RequiredLevel}\nRAM: {Ram} GB\nPorts: {Ports}\nRequired ports: {RequiredPorts}";
    public string ReviewSummary => $"hostname       {PreviewHostname}\ntemplate       {Template}\nmax money      ${MaxMoney}\ndifficulty     {Difficulty}\nrequired level {RequiredLevel}\nRAM            {Ram} GB\nports          {Ports}\nrequired ports {RequiredPorts}\nconnection     {Neighbour} → {PreviewHostname}\nfile           network.json";

    partial void OnCurrentStepChanged(int value) => NotifyStepState();
    partial void OnTemplateChanged(string value) => NotifyPreview();
    partial void OnHostnameChanged(string value) => NotifyPreview();
    partial void OnMaxMoneyChanged(string value) => NotifyPreview();
    partial void OnDifficultyChanged(string value) => NotifyPreview();
    partial void OnRequiredLevelChanged(string value) => NotifyPreview();
    partial void OnRamChanged(string value) => NotifyPreview();
    partial void OnPortsChanged(string value) => NotifyPreview();
    partial void OnRequiredPortsChanged(string value) => NotifyPreview();
    partial void OnNeighbourChanged(string value) => NotifyPreview();

    [RelayCommand] private void GoToStep(int step) => CurrentStep = Math.Clamp(step, 0, StepNames.Length - 1);
    [RelayCommand] private void NextStep() => GoToStep(CurrentStep + 1);
    [RelayCommand] private void PreviousStep() => GoToStep(CurrentStep - 1);

    private void NotifyStepState()
    {
        OnPropertyChanged(nameof(StepName));
        OnPropertyChanged(nameof(StepStatus));
        OnPropertyChanged(nameof(CanGoPrevious));
        OnPropertyChanged(nameof(CanGoNext));
    }

    private void NotifyPreview()
    {
        OnPropertyChanged(nameof(PreviewHostname));
        OnPropertyChanged(nameof(PreviewConnection));
        OnPropertyChanged(nameof(PreviewDetails));
        OnPropertyChanged(nameof(ReviewSummary));
    }
}
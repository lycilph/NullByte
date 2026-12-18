using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NullByte.ContentEditor.ViewModels.Wizards;

/// <summary>Owns the editable state, payload validation and preview for narrative events.</summary>
public partial class EventWizardViewModel : ObservableObject
{
    private static readonly string[] StepNames = ["Identity", "Trigger", "Filters", "Delivery", "Message"];
    private static readonly string[] TriggerOptions = ["server.hack-completed", "server.root-access-gained", "network.servers-discovered"];

    [ObservableProperty] private int currentStep;
    [ObservableProperty] private string eventId = "system.tidelane-first-hack";
    [ObservableProperty] private string trigger = TriggerOptions[0];
    [ObservableProperty] private string filters = "succeeded = true\ntargetHostname = tidelane-exchange";
    [ObservableProperty] private string delivery = "Run once per matching fact";
    [ObservableProperty] private string message = "First access to {hostname} transferred {moneyTransferred}.";

    public IReadOnlyList<string> Triggers => TriggerOptions;
    public IReadOnlyList<string> DeliveryOptions { get; } = ["Run once per matching fact", "Run every time the fact matches"];
    public string StepName => StepNames[CurrentStep];
    public string StepStatus => $"Step {CurrentStep + 1} of 5 · {StepName}";
    public bool CanGoPrevious => CurrentStep > 0;
    public bool CanGoNext => CurrentStep < StepNames.Length - 1;
    public string AvailablePayload => Trigger switch
    {
        "server.root-access-gained" => "Available payload: hostname · succeeded",
        "network.servers-discovered" => "Available payload: hostnames",
        _ => "Available payload: hostname · targetHostname · moneyTransferred · succeeded"
    };
    public string TerminalPreview => Regex.Replace(Message, @"\{([^{}]+)\}", match =>
        Payload.TryGetValue(match.Groups[1].Value, out var value) ? value : match.Value);
    public IReadOnlyList<string> UnknownPlaceholders => Regex.Matches(Message, @"\{([^{}]+)\}")
        .Select(match => match.Groups[1].Value)
        .Where(key => !Payload.ContainsKey(key))
        .Distinct(StringComparer.Ordinal)
        .ToArray();
    public bool HasValidPlaceholders => UnknownPlaceholders.Count == 0;
    public string ValidationMessage => HasValidPlaceholders
        ? "✓ All message placeholders are available in the selected fact payload."
        : $"✕ Unknown placeholder(s): {string.Join(", ", UnknownPlaceholders)}";
    public string ReviewSummary => $"id          {EventId}\ntrigger     {Trigger}\nfilters     {Filters.Replace("\n", " ; ")}\ndelivery    {Delivery}\nmessage     {Message.Replace("\n", " ")}";
    private Dictionary<string, string> Payload => Trigger switch
    {
        "server.root-access-gained" => new(StringComparer.Ordinal) { ["hostname"] = "tidelane-exchange", ["succeeded"] = "true" },
        "network.servers-discovered" => new(StringComparer.Ordinal) { ["hostnames"] = "n00dles, harbor, ledgerline" },
        _ => new(StringComparer.Ordinal) { ["hostname"] = "tidelane-exchange", ["targetHostname"] = "tidelane-exchange", ["moneyTransferred"] = "$625,000", ["succeeded"] = "true" }
    };

    partial void OnCurrentStepChanged(int value) => NotifyStepState();
    partial void OnEventIdChanged(string value) => NotifyPreview();
    partial void OnTriggerChanged(string value) => NotifyPreview();
    partial void OnFiltersChanged(string value) => NotifyPreview();
    partial void OnDeliveryChanged(string value) => NotifyPreview();
    partial void OnMessageChanged(string value) => NotifyPreview();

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
        OnPropertyChanged(nameof(AvailablePayload));
        OnPropertyChanged(nameof(TerminalPreview));
        OnPropertyChanged(nameof(UnknownPlaceholders));
        OnPropertyChanged(nameof(HasValidPlaceholders));
        OnPropertyChanged(nameof(ValidationMessage));
        OnPropertyChanged(nameof(ReviewSummary));
    }
}
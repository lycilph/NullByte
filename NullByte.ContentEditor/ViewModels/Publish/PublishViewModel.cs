using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NullByte.ContentEditor.ViewModels.Publish;

/// <summary>Owns the publish prototype's acknowledgement, gate and simulation state.</summary>
public partial class PublishViewModel : ObservableObject
{
    [ObservableProperty]
    private bool fixFault;

    [ObservableProperty]
    private bool acknowledgeCapability;

    [ObservableProperty]
    private bool acknowledgeEmptyGrants;

    [ObservableProperty]
    private string gateStatus = "BLOCKED · 1 error and 2 unacknowledged warnings";

    [ObservableProperty]
    private string gateSeverity = "Danger";

    [ObservableProperty]
    private string simulationResult = "No files have been written. This page is a visual prototype.";

    [ObservableProperty]
    private bool simulationCompleted;

    public bool CanSimulatePublish => FixFault && AcknowledgeCapability && AcknowledgeEmptyGrants;

    partial void OnFixFaultChanged(bool value) => UpdateGate();

    partial void OnAcknowledgeCapabilityChanged(bool value) => UpdateGate();

    partial void OnAcknowledgeEmptyGrantsChanged(bool value) => UpdateGate();

    [RelayCommand(CanExecute = nameof(CanSimulatePublish))]
    private void SimulatePublish()
    {
        SimulationCompleted = true;
        SimulationResult = "Simulation complete: network.json, progression.json and narrative/events.json would be eligible. No files were written.";
    }

    private void UpdateGate()
    {
        if (!FixFault)
        {
            GateStatus = "BLOCKED · 1 error in narrative/events.json";
            GateSeverity = "Danger";
        }
        else if (!AcknowledgeCapability || !AcknowledgeEmptyGrants)
        {
            GateStatus = "READY WITH WARNINGS · acknowledge both warnings to continue";
            GateSeverity = "Warning";
        }
        else
        {
            GateStatus = "READY · all errors resolved and warnings acknowledged";
            GateSeverity = "Ready";
        }

        SimulationResult = "No files have been written. This page is a visual prototype.";
        SimulationCompleted = false;
        SimulatePublishCommand.NotifyCanExecuteChanged();
    }
}

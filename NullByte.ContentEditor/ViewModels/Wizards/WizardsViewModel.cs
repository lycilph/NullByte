using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NullByte.ContentEditor.ViewModels.Wizards;

/// <summary>Owns wizard routing state; individual wizard forms are rendered by the feature view.</summary>
public partial class WizardsViewModel : ObservableObject
{
    [ObservableProperty]
    private string? currentWizard;

    public ServerWizardViewModel Server { get; } = new();
    public EventWizardViewModel Event { get; } = new();

    [RelayCommand]
    private void OpenWizard(string wizard)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wizard);
        if (wizard is not ("Server" or "Event"))
            throw new ArgumentOutOfRangeException(nameof(wizard), wizard, "Unknown wizard.");
        CurrentWizard = wizard;
    }

    [RelayCommand]
    private void ReturnToDirectory() => CurrentWizard = null;
}

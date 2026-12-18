using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NullByte.ContentEditor.ViewModels.Shell;

/// <summary>
/// Owns shell navigation state and forwards navigation intent to the WPF shell.
/// View construction remains in the view layer and is resolved in a later F1.1 step.
/// </summary>
public partial class ShellViewModel : ObservableObject
{
    [ObservableProperty]
    private string currentSurface = "Workspace";

    [ObservableProperty]
    private string selectedCategory = "Servers";

    public event EventHandler<string>? SurfaceRequested;
    public event EventHandler<string>? CategoryRequested;

    [RelayCommand]
    private void Navigate(string surface)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surface);
        CurrentSurface = surface;
        SurfaceRequested?.Invoke(this, surface);
    }

    [RelayCommand]
    private void SelectCategory(string category)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        SelectedCategory = category;
        CategoryRequested?.Invoke(this, category);
    }
}

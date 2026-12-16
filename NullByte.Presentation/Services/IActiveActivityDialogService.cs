using NullByte.ViewModels.Workspace;
using NullByte.ViewModels.Workspace.Activities;

namespace NullByte.Presentation.Services;

/// <summary>
/// Shows and hides the blocking focused-activity dialog in the application shell.
/// Implementations keep all MahApps types inside the WPF presentation layer;
/// callers must invoke the methods on the WPF dispatcher thread.
/// </summary>
public interface IActiveActivityDialogService
{
    /// <summary>
    /// Shows the dialog bound to <paramref name="viewModel"/> and completes when
    /// the dialog is hidden. Showing while the dialog is already shown awaits
    /// the existing dialog instead of opening a second one.
    /// </summary>
    Task ShowAsync(ActiveActivityViewModel viewModel);

    /// <summary>Hides the dialog if it is currently shown.</summary>
    Task HideAsync();
}

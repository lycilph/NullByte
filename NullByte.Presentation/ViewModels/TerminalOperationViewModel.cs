using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Projection;

namespace NullByte.Presentation.ViewModels;

/// <summary>
/// Progress of the timed operation started from the interactive terminal.
/// Script-owned operations are ignored.
/// </summary>
public sealed partial class TerminalOperationViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly ViewProjection projection;
    private long operationId;

    public TerminalOperationViewModel(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        projection = ViewProjection.Bind(
            game,
            dispatcher,
            static view => view.Operations.Active.IsDefaultOrEmpty
                ? null
                : view.Operations.Active.FirstOrDefault(operation => operation.Owner == Actor.Terminal),
            Apply);
    }

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    [ObservableProperty]
    public partial string Heading { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Description { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double ProgressPercent { get; set; }

    public void Dispose() => projection.Dispose();

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (!IsActive)
            return;

        // A rejection means the operation already finished, so there is nothing to report.
        await game.SendAsync(new CancelOperationCommand(operationId), Actor.Terminal);
    }

    private void Apply(OperationView? operation)
    {
        // The last values are kept so the panel does not blank while it animates out.
        if (operation is null)
        {
            IsActive = false;
            return;
        }

        var type = operation.Type.ToUpperInvariant();
        operationId = operation.Id;
        Heading = $"{type} IN PROGRESS";
        Description = $"{type}  /  {operation.TargetHostname}";
        ProgressPercent = operation.Progress * 100;
        IsActive = true;
    }
}

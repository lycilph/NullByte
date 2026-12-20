using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Contracts;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using System.Globalization;
using System.Reactive.Linq;

namespace NullByte.Presentation.ViewModels;

public sealed partial class OperationsViewModel : ObservableObject, IDisposable
{
    private readonly IDisposable subscription;

    [ObservableProperty]
    public partial string OperationsText { get; set; } = string.Empty;

    public OperationsViewModel(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        subscription = game.Views
            .Select(view => view.Operations)
            .Subscribe(operations => dispatcher.Post(() => Apply(operations)));
        Apply(game.Current.Operations);
    }

    public void Dispose() => subscription.Dispose();

    private void Apply(OperationsView operations)
    {
        OperationsText = operations.Active.IsDefaultOrEmpty
            ? "No active operations"
            : string.Join(Environment.NewLine, operations.Active.Select(operation =>
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"#{operation.Id} {operation.Type} {operation.TargetHostname} ({operation.Threads} threads) " +
                    $"{operation.Elapsed.TotalSeconds:0.0}s / {operation.Duration.TotalSeconds:0.0}s ({operation.Progress * 100:0}%)")));
    }
}

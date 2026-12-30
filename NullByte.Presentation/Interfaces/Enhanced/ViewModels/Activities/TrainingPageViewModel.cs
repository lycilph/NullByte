using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

/// <summary>Placeholder until T3 implements FitNet training.</summary>
public sealed class TrainingPageViewModel : ActivityPageViewModel
{
    public TrainingPageViewModel(IGameSession session, ActivityPresenter activity, IDispatcher dispatcher)
        : base(session, activity, dispatcher)
    {
        Title = "Biometric scan";
    }

    protected override void ApplyCatalog(ActivityCatalogQueryResult catalog)
    {
        SetContextStatus("Training is scheduled for the next implementation step.");
    }

    protected override void ApplyView(GameView view)
    {
    }

    protected override bool BelongsToPage(ActivityTarget target) => target is ActivityTarget.Training;
}

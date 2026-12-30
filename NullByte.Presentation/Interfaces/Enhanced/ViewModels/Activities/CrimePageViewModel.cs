using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

/// <summary>Placeholder until T4 implements ShadeNet crime.</summary>
public sealed class CrimePageViewModel : ActivityPageViewModel
{
    public CrimePageViewModel(IGameSession session, ActivityPresenter activity, IDispatcher dispatcher)
        : base(session, activity, dispatcher)
    {
        Title = "Dossier";
    }

    protected override void ApplyCatalog(ActivityCatalogQueryResult catalog)
    {
        SetContextStatus("Crime is scheduled for a later implementation step.");
    }

    protected override void ApplyView(GameView view)
    {
    }

    protected override bool BelongsToPage(ActivityTarget target) => target is ActivityTarget.Crime;
}

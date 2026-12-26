using NullByte.Core.Runtime;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Activities;

internal static class ActivitiesFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<StartStudyCommand, StudyStartResult>(
            new DelegateCommandHandler<StartStudyCommand, StudyStartResult>(ActivityHandlers.Handle));
        registry.RegisterCommand<StartTrainingCommand, TrainingStartResult>(
            new DelegateCommandHandler<StartTrainingCommand, TrainingStartResult>(ActivityHandlers.Handle));
        registry.RegisterCommand<StartCrimeCommand, CrimeStartResult>(
            new DelegateCommandHandler<StartCrimeCommand, CrimeStartResult>(ActivityHandlers.Handle));
        registry.RegisterCommand<StopActivityCommand, bool>(
            new DelegateCommandHandler<StopActivityCommand, bool>(ActivityHandlers.Handle));
        registry.RegisterCommand<SetActivityModeCommand, bool>(
            new DelegateCommandHandler<SetActivityModeCommand, bool>(ActivityHandlers.Handle));
        registry.RegisterQuery<GetActivityCatalogQuery, ActivityCatalogQueryResult>(
            new DelegateQueryHandler<GetActivityCatalogQuery, ActivityCatalogQueryResult>(ActivityHandlers.Handle));
        registry.RegisterUpdate(new ActivitiesUpdateHandler(), 200);
    }
}

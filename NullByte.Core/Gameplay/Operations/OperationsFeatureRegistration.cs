using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Operations;

internal static class OperationsFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<HackCommand, HackResult>(
            new DelegateCommandHandler<HackCommand, HackResult>(OperationHandlers.Handle));
        registry.RegisterCommand<GrowCommand, GrowResult>(
            new DelegateCommandHandler<GrowCommand, GrowResult>(OperationHandlers.Handle));
        registry.RegisterCommand<WeakenCommand, WeakenResult>(
            new DelegateCommandHandler<WeakenCommand, WeakenResult>(OperationHandlers.Handle));
        registry.RegisterCommand<BackdoorCommand, BackdoorResult>(
            new DelegateCommandHandler<BackdoorCommand, BackdoorResult>(OperationHandlers.Handle));
        registry.RegisterCommand<SleepCommand, SleepResult>(
            new DelegateCommandHandler<SleepCommand, SleepResult>(OperationHandlers.Handle));
        registry.RegisterCommand<CancelOperationCommand, bool>(
            new DelegateCommandHandler<CancelOperationCommand, bool>(OperationHandlers.Handle));
        registry.RegisterCommand<CancelOwnedOperationsCommand, int>(
            new DelegateCommandHandler<CancelOwnedOperationsCommand, int>(OperationHandlers.Handle));
        registry.RegisterCommand<SetSimulationSpeedCommand, double>(
            new DelegateCommandHandler<SetSimulationSpeedCommand, double>(OperationHandlers.Handle));
        registry.RegisterCommand<SetPausedCommand, bool>(
            new DelegateCommandHandler<SetPausedCommand, bool>(OperationHandlers.Handle));
        registry.RegisterUpdate(new OperationsUpdateHandler(), 100);
    }
}

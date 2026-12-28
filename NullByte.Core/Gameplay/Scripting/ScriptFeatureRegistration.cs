using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Scripting;

internal static class ScriptFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<RecordScriptStartedCommand, bool>(
            new DelegateCommandHandler<RecordScriptStartedCommand, bool>(ScriptHandlers.Handle));
        registry.RegisterCommand<StartScriptProcessCommand, int>(
            new DelegateCommandHandler<StartScriptProcessCommand, int>(ScriptHandlers.Handle));
        registry.RegisterCommand<CompleteScriptProcessCommand, ScriptProcessInfo>(
            new DelegateCommandHandler<CompleteScriptProcessCommand, ScriptProcessInfo>(ScriptHandlers.Handle));
        registry.RegisterCommand<KillScriptProcessCommand, bool>(
            new DelegateCommandHandler<KillScriptProcessCommand, bool>(ScriptHandlers.Handle));
        registry.RegisterCommand<KillAllScriptProcessesCommand, int>(
            new DelegateCommandHandler<KillAllScriptProcessesCommand, int>(ScriptHandlers.Handle));
        registry.RegisterCommand<SetScriptStorageCommand, bool>(
            new DelegateCommandHandler<SetScriptStorageCommand, bool>(ScriptHandlers.Handle));
        registry.RegisterCommand<RemoveScriptStorageCommand, bool>(
            new DelegateCommandHandler<RemoveScriptStorageCommand, bool>(ScriptHandlers.Handle));
        registry.RegisterCommand<ClearScriptStorageCommand, bool>(
            new DelegateCommandHandler<ClearScriptStorageCommand, bool>(ScriptHandlers.Handle));
        registry.RegisterCommand<QueuePendingScriptRestartsCommand, int>(
            new DelegateCommandHandler<QueuePendingScriptRestartsCommand, int>(ScriptHandlers.Handle));
        registry.RegisterCommand<ClaimPendingScriptRestartsCommand, ImmutableArray<PersistedScriptProcess>>(
            new DelegateCommandHandler<ClaimPendingScriptRestartsCommand, ImmutableArray<PersistedScriptProcess>>(ScriptHandlers.Handle));

        registry.RegisterQuery<GetScriptProcessesQuery, ImmutableArray<ScriptProcessInfo>>(
            new DelegateQueryHandler<GetScriptProcessesQuery, ImmutableArray<ScriptProcessInfo>>(ScriptHandlers.Handle));
        registry.RegisterQuery<GetScriptProcessQuery, ScriptProcessInfo?>(
            new DelegateQueryHandler<GetScriptProcessQuery, ScriptProcessInfo?>(ScriptHandlers.Handle));
        registry.RegisterQuery<GetServerUsedRamQuery, double>(
            new DelegateQueryHandler<GetServerUsedRamQuery, double>(ScriptHandlers.Handle));
        registry.RegisterQuery<GetScriptStorageQuery, ImmutableDictionary<string, PersistedScriptValue>?>(
            new DelegateQueryHandler<GetScriptStorageQuery, ImmutableDictionary<string, PersistedScriptValue>?>(ScriptHandlers.Handle));
        registry.RegisterQuery<GetPendingScriptRestartsQuery, ImmutableArray<PersistedScriptProcess>>(
            new DelegateQueryHandler<GetPendingScriptRestartsQuery, ImmutableArray<PersistedScriptProcess>>(ScriptHandlers.Handle));
    }
}

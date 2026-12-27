using NullByte.Core.Runtime;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Chronicle;

internal static class ChronicleFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<MarkNarrativeSeenCommand, bool>(
            new DelegateCommandHandler<MarkNarrativeSeenCommand, bool>(ChronicleHandlers.Handle));
        registry.RegisterCommand<CompleteDialogueEntryCommand, bool>(
            new DelegateCommandHandler<CompleteDialogueEntryCommand, bool>(ChronicleHandlers.Handle));
        registry.RegisterQuery<GetDialogueEntriesQuery, DialogueEntriesQueryResult>(
            new DelegateQueryHandler<GetDialogueEntriesQuery, DialogueEntriesQueryResult>(ChronicleHandlers.Handle));
        registry.RegisterQuery<GetDialogueConversationQuery, DialogueConversationQueryResult?>(
            new DelegateQueryHandler<GetDialogueConversationQuery, DialogueConversationQueryResult?>(ChronicleHandlers.Handle));
        registry.RegisterQuery<GetJournalGuideQuery, JournalGuideQueryResult>(
            new DelegateQueryHandler<GetJournalGuideQuery, JournalGuideQueryResult>(ChronicleHandlers.Handle));
    }
}

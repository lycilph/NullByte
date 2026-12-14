using System.Collections.Immutable;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;

namespace NullByte.Core.Narrative;

internal sealed class GetDialogueEntriesQueryHandler(DialogueRuntime runtime)
    : IGameQueryHandler<GetDialogueEntriesQuery, ImmutableArray<DialogueEntrySummary>>
{
    private readonly DialogueRuntime runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));

    public ImmutableArray<DialogueEntrySummary> Handle(GetDialogueEntriesQuery query, GameState state) =>
        runtime.GetEntries(state);
}

internal sealed class GetDialogueConversationQueryHandler(DialogueRuntime runtime)
    : IGameQueryHandler<GetDialogueConversationQuery, DialogueConversationView?>
{
    private readonly DialogueRuntime runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));

    public DialogueConversationView? Handle(GetDialogueConversationQuery query, GameState state) =>
        runtime.GetConversation(state, query.EntryId, query.SelectedReplyIds);
}

internal sealed class CompleteDialogueEntryCommandHandler(DialogueRuntime runtime)
    : ICommandHandler<CompleteDialogueEntryCommand, bool>
{
    private readonly DialogueRuntime runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));

    public CommandResult<bool> Handle(
        CompleteDialogueEntryCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);

        return runtime.TryComplete(
                state,
                command.EntryId,
                command.Kind,
                command.SelectedReplyIds,
                out var code,
                out var message)
            ? CommandResult<bool>.Success(true)
            : CommandResult<bool>.Rejected(code, message);
    }
}

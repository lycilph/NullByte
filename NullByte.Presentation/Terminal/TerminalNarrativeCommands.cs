using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Progression;

namespace NullByte.Presentation.Terminal;

public sealed class TerminalNarrativeCommands
{
    private readonly IGame game;

    public TerminalNarrativeCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public async Task<IReadOnlyList<TerminalEntry>> JournalAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: journal")];

        var entries = game.Current.Narrative.Entries;
        if (entries.IsDefaultOrEmpty)
            return [new("No narrative entries.", TerminalEntryKind.System)];

        var lines = new List<TerminalEntry>(entries.Length);
        var unseen = new List<long>();
        foreach (var entry in entries)
        {
            if (entry.Seen)
            {
                lines.Add(new(entry.Text, TerminalEntryKind.Output));
                continue;
            }

            lines.Add(new($"[new] {entry.Text}", TerminalEntryKind.Output));
            unseen.Add(entry.EntryId);
        }

        foreach (var entryId in unseen)
        {
            var result = await game.SendAsync(new MarkNarrativeSeenCommand(entryId), Actor.Terminal, cancellationToken);
            if (!result.IsSuccess)
                return [TerminalFormat.Error(result.Message ?? "Unable to mark narrative entry seen.")];
        }

        return lines;
    }
}

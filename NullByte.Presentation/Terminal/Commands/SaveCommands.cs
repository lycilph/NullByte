using NullByte.Core.Contracts;
using NullByte.Presentation.Persistence;
using System.IO;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class SaveCommands
{
    private readonly IGameSession session;
    private readonly ISaveGameService saves;
    private readonly ScriptRunner scripts;

    public SaveCommands(IGameSession session, ISaveGameService saves, ScriptRunner scripts)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(saves);
        ArgumentNullException.ThrowIfNull(scripts);
        this.session = session;
        this.saves = saves;
        this.scripts = scripts;
    }

    public static IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(
        IGameSession? session,
        ISaveGameService? saveService,
        ScriptRunner scripts,
        TerminalCompletionComponents components)
    {
        const string saveHelp = "  save [slot]          Save the game to a slot (default: default)";
        const string loadHelp = "  load [slot]          Load the game from a slot (default: default)";

        if (session is null || saveService is null)
        {
            return
            [
                new(
                    "save",
                    saveHelp,
                    static () => true,
                    PersistenceNotConfigured,
                    isCompletionAvailable: static () => false),
                new(
                    "load",
                    loadHelp,
                    static () => true,
                    PersistenceNotConfigured,
                    isCompletionAvailable: static () => false)
            ];
        }

        var commands = new SaveCommands(session, saveService, scripts);
        return
        [
            new(
                "save",
                saveHelp,
                static () => true,
                commands.SaveAsync,
                [new TerminalArgumentCompletion(components.SaveSlots)]),
            new(
                "load",
                loadHelp,
                static () => true,
                commands.LoadAsync,
                [new TerminalArgumentCompletion(components.SaveSlots)])
        ];
    }

    public async Task<IReadOnlyList<TerminalEntry>> SaveAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count > 2)
            return [TerminalFormat.Error("Usage: save [slot]")];

        var slot = arguments.Count == 2 ? arguments[1] : SaveGameService.DefaultSlot;
        if (!SaveGameService.IsValidSlotName(slot))
            return [InvalidSlot(slot)];

        try
        {
            await saves.SaveAsync(session, slot, cancellationToken).ConfigureAwait(false);
            return [new($"Saved slot '{slot}'.", TerminalEntryKind.System)];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return [TerminalFormat.Error($"Save failed: {exception.Message}")];
        }
    }

    public async Task<IReadOnlyList<TerminalEntry>> LoadAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count > 2)
            return [TerminalFormat.Error("Usage: load [slot]")];

        var slot = arguments.Count == 2 ? arguments[1] : SaveGameService.DefaultSlot;
        if (!SaveGameService.IsValidSlotName(slot))
            return [InvalidSlot(slot)];

        IGame? replacement = null;
        try
        {
            replacement = await saves.LoadAsync(slot, cancellationToken).ConfigureAwait(false);
            await scripts.CancelAllAsync().ConfigureAwait(false);
            session.Replace(replacement);
            replacement = null;
            return [new($"Loaded slot '{slot}'.", TerminalEntryKind.System)];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (FileNotFoundException exception)
        {
            return [TerminalFormat.Error(exception.Message)];
        }
        catch (Exception exception)
        {
            return [TerminalFormat.Error($"Load failed: {exception.Message}")];
        }
        finally
        {
            if (replacement is IDisposable disposable)
                disposable.Dispose();
        }
    }

    private static Task<IReadOnlyList<TerminalEntry>> PersistenceNotConfigured(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TerminalEntry>>([TerminalFormat.Error("Persistence is not configured.")]);

    private static TerminalEntry InvalidSlot(string slot) =>
        TerminalFormat.Error(
            $"Invalid save slot '{slot}'. Use 1-{SaveGameService.MaxSlotLength} letters, digits, '-' or '_'.");
}

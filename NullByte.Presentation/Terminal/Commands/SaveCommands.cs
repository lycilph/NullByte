using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Presentation.Persistence;
using NullByte.Scripting;
using System.IO;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class SaveCommands
{
    private readonly IGameSession session;
    private readonly ISaveGameService saves;
    private readonly ScriptRuntime scripts;

    public SaveCommands(IGameSession session, ISaveGameService saves, ScriptRuntime scripts)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(saves);
        ArgumentNullException.ThrowIfNull(scripts);
        this.session = session;
        this.saves = saves;
        this.scripts = scripts;
    }

    public static IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(
        IGame game,
        IGameSession? session,
        ISaveGameService? saveService,
        ScriptRuntime scripts,
        TerminalCompletionComponents components)
    {
        ArgumentNullException.ThrowIfNull(game);
        Func<bool> available = () => TerminalCapabilities.IsUnlocked(game, UnlockIds.HostControls);
        const string saveHelp = "  save [slot]          Save the game to a slot (default: default)";
        const string loadHelp = "  load [slot]          Load the game from a slot (default: default)";

        if (session is null || saveService is null)
        {
            return
            [
                new(
                    "save",
                    saveHelp,
                    available,
                    PersistenceNotConfigured,
                    isCompletionAvailable: static () => false),
                new(
                    "load",
                    loadHelp,
                    available,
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
                available,
                commands.SaveAsync,
                [new TerminalArgumentCompletion(components.ManualSaveSlots)]),
            new(
                "load",
                loadHelp,
                available,
                commands.LoadAsync,
                [new TerminalArgumentCompletion(components.SaveSlots)])
        ];
    }

    public async Task<IReadOnlyList<TerminalEntry>> SaveAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (TryResolveSlot(arguments, "Usage: save [slot]", out var slot) is { } slotError)
            return [slotError];
        if (SaveGameService.IsReservedSlotName(slot))
        {
            return
            [
                TerminalFormat.Error(
                    $"Save slot '{SaveGameService.AutosaveSlot}' is reserved for automatic saves.")
            ];
        }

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
        if (TryResolveSlot(arguments, "Usage: load [slot]", out var slot) is { } slotError)
            return [slotError];

        try
        {
            await saves.LoadAndReplaceAsync(
                slot,
                _ => scripts.SuspendAsync(),
                replacement => session.Replace(replacement),
                cancellationToken).ConfigureAwait(false);
            await scripts.RestartPendingAsync(CancellationToken.None).ConfigureAwait(false);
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
    }

    private static Task<IReadOnlyList<TerminalEntry>> PersistenceNotConfigured(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TerminalEntry>>([TerminalFormat.Error("Persistence is not configured.")]);

    private static TerminalEntry? TryResolveSlot(
        IReadOnlyList<string> arguments,
        string usage,
        out string slot)
    {
        slot = arguments.Count == 2 ? arguments[1] : SaveGameService.DefaultSlot;
        if (arguments.Count > 2)
            return TerminalFormat.Error(usage);
        if (!SaveGameService.IsValidSlotName(slot))
        {
            return TerminalFormat.Error(
                $"Invalid save slot '{slot}'. Use 1-{SaveGameService.MaxSlotLength} letters, digits, '-' or '_'.");
        }

        return null;
    }
}

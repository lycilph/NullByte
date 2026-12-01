using NullByte.ConsoleUI.Commands;
using NullByte.ConsoleUI.Configuration;
using NullByte.ConsoleUI.Terminal;
using NullByte.ConsoleUI.Terminal.TabCompletion;
using NullByte.Core.Domain;
using NullByte.Core.Persistence;
using NullByte.Core.Services;
using NullByte.Editor;
using NullByte.Shell;
using NullByte.Shell.Persistence;

namespace NullByte.ConsoleUI;

public sealed class GameHost(
    IGameTerminal terminal,
    SaveManager saveManager,
    GameSessionOptions baseOptions,
    AppSettings settings) : IAsyncDisposable
{
    private const string workingDirectoryResetMessage = "The current directory no longer exists. Back at /.";

    private readonly TimeSpan autosaveInterval = TimeSpan.FromMinutes(5);
    private readonly HostRequestMailbox hostRequests = new();
    public event Action? SessionChanged;

    private bool shutdownRequested;
    public IExternalEditorStatus? ExternalEditorStatus { get; set; }
    public GameSession? Session => game?.Session;
    private Game? currentGame;
    private Game? game
    {
        get => currentGame;
        set
        {
            currentGame = value;
            if (value is not null) SessionChanged?.Invoke();
        }
    }

    // Everything that belongs to one session and goes away with it.
    private sealed record Game(
        GameSession Session,
        CommandDispatcher Dispatcher,
        CompletionCatalog Completion,
        AutosaveService Autosave,
        Action<ActivityEndInfo> ActivityEndedHandler,
        NarrativeMessageQueue Messages);

    public async Task StartAsync(bool resumeAutosave, bool freeplay = false)
    {
        if (resumeAutosave)
        {
            var restored = await TryLoadAsync(AutosaveService.Slot, reportMissing: false);
            if (restored is not null)
            {
                terminal.WriteLine("Continuing from your autosave (start with --new for a new game).");
                game = await StartGameAsync(restored);
                terminal.WriteLine($"Game thread ready. Game time: {game.Session.Clock.Elapsed.TotalSeconds:F3}s");
                return;
            }
        }

        game = await StartGameAsync(restored: null, freeplay: freeplay);
        WriteStartupMessage();
    }

    public async Task RunAsync()
    {
        await foreach (var commandLine in terminal.ReadCommandsAsync())
        {
            if (string.IsNullOrWhiteSpace(commandLine))
                continue;

            var current = game ?? throw new InvalidOperationException("The game has not been started.");

            try
            {
                await current.Session.GameThread.InvokeAsync(async () =>
                {
                    try
                    {
                        terminal.SetInputEnabled(false);

                        // Narrative messages published while the command runs wait until its own output is done.
                        current.Messages.BeginCommand();

                        try
                        {
                            // A directory deleted since the last command (by a script or the editor) takes the player back to the root.
                            var workingDirectory = new WorkingDirectory(current.Session.State);
                            if (workingDirectory.ResetIfMissing())
                                terminal.WriteLine(workingDirectoryResetMessage);

                            await current.Dispatcher.DispatchAsync(commandLine);

                            // The command itself may have deleted it.
                            if (workingDirectory.ResetIfMissing())
                                terminal.WriteLine(workingDirectoryResetMessage);
                        }
                        finally
                        {
                            // Also when the command failed: held messages are never left behind.
                            current.Messages.EndCommand();
                        }

                        // Update terminal prompt
                        terminal.SetPrompt(BuildPrompt(current.Session));
                    }
                    finally
                    {
                        terminal.SetInputEnabled(true);
                        // Commands such as scan and connect change what can be completed.
                        current.Completion.Refresh();
                    }
                });
            }
            catch (OperationCanceledException) when (terminal.StoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (InvalidOperationException) when (!current.Session.GameThread.IsRunning)
            {
                return;
            }
            catch (Exception exception)
            {
                terminal.WriteLine($"Command failed: {exception.Message}");
            }

            if (hostRequests.Take() is not { } request)
                continue;

            switch (request)
            {
                case HostRequest.Shutdown:
                    shutdownRequested = true;
                    return;

                case HostRequest.Reset reset:
                    await ResetAsync(reset.Freeplay);
                    break;

                case HostRequest.Load load:
                    await LoadAsync(load.Slot);
                    break;

                case HostRequest.Install install:
                    await InstallAsync(install);
                    break;

                default:
                    throw new InvalidOperationException($"Unknown host request: {request.GetType().Name}");
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        var current = game;
        game = null;

        if (current is null)
            return;

        DetachActivityEndedHandler(current);
        await current.Autosave.DisposeAsync();

        if (shutdownRequested && current.Session.GameThread.IsRunning)
        {
            try
            {
                await saveManager.SaveAsync(current.Session, AutosaveService.Slot);
            }
            catch (Exception exception)
            {
                terminal.WriteLine($"Could not save on exit: {exception.Message}");
            }
        }

        await current.Session.DisposeAsync();
    }

    private async Task ResetAsync(bool freeplay = false)
    {
        // Typed input would otherwise queue up and run in the new game.
        terminal.SetInputEnabled(false);

        var old = game ?? throw new InvalidOperationException("The game has not been started.");

        try
        {
            // Stop the old autosave service first. Otherwise it could recreate
            // the autosave immediately after it has been deleted.
            await old.Autosave.DisposeAsync();

            try
            {
                await saveManager.DeleteAsync(AutosaveService.Slot);
            }
            catch (Exception exception)
            {
                terminal.WriteLine($"Could not delete the autosave: {exception.Message}");
                terminal.WriteLine("The current game is unchanged.");

                // The session is still valid, so restore autosaving before
                // returning control to the player.
                var autosave = new AutosaveService(
                    saveManager,
                    old.Session,
                    terminal,
                    autosaveInterval);

                currentGame = old with { Autosave = autosave };
                return;
            }

            DetachActivityEndedHandler(old);
            await old.Session.DisposeAsync();

            game = await StartGameAsync(restored: null, freeplay);

            terminal.WriteLine(freeplay
                ? "A new Freeplay game has started."
                : "A new game has started.");
            terminal.WriteLine($"Game time: {game.Session.Clock.Elapsed.TotalSeconds:F3}s");
        }
        finally
        {
            terminal.SetInputEnabled(true);
        }
    }

    // Installing augmentations replaces the session with one that starts from the state the game thread built for it.
    private async Task InstallAsync(HostRequest.Install install)
    {
        // Typed input would otherwise queue up and run in the new game.
        terminal.SetInputEnabled(false);

        try
        {
            var old = game ?? throw new InvalidOperationException("The game has not been started.");

            await old.Autosave.DisposeAsync();
            DetachActivityEndedHandler(old);
            await old.Session.DisposeAsync();

            game = await StartGameAsync(restored: null, nextState: install.NextState, gameTime: install.GameTime);

            // The autosave still holds the run that has just ended, so replace it at once.
            try
            {
                await saveManager.SaveAsync(game.Session, AutosaveService.Slot);
            }
            catch (Exception exception)
            {
                terminal.WriteLine($"Could not save the new run: {exception.Message}");
            }

            terminal.WriteLine("Your augmentations are installed. A new run has started.");
            terminal.WriteLine("Your factions will invite you again once you meet their conditions (factions).");
        }
        finally
        {
            terminal.SetInputEnabled(true);
        }
    }

    private async Task LoadAsync(string slot)
    {
        // Typed input would otherwise queue up and run in the new game.
        terminal.SetInputEnabled(false);

        try
        {
            // Read and validate first. Only a save that loads cleanly replaces the running game.
            var restored = await TryLoadAsync(slot, reportMissing: true);
            if (restored is null)
            {
                terminal.WriteLine("The current game is unchanged.");
                return;
            }

            var old = game!;
            await old.Autosave.DisposeAsync();
            DetachActivityEndedHandler(old);
            await old.Session.DisposeAsync();

            game = await StartGameAsync(restored);

            terminal.WriteLine($"Loaded '{slot}'. Game time: {restored.GameTime.TotalSeconds:F3}s");
        }
        finally
        {
            terminal.SetInputEnabled(true);
        }
    }

    private async Task<RestoredGame?> TryLoadAsync(string slot, bool reportMissing)
    {
        try
        {
            var restored = await saveManager.LoadAsync(slot);

            if (restored is null && reportMissing)
                terminal.WriteLine($"No save named '{slot}'.");

            // Parts of the save that the game no longer has: the rest of it loads fine, but say so.
            foreach (var warning in restored?.Warnings ?? [])
                terminal.WriteLine($"Warning: {warning}");

            return restored;
        }
        catch (Exception exception) when (exception is SaveFormatException or IOException or UnauthorizedAccessException)
        {
            terminal.WriteLine($"Could not load '{slot}': {exception.Message}");
            return null;
        }
    }

    private async Task<Game> StartGameAsync(
        RestoredGame? restored,
        bool freeplay = false,
        GameState? nextState = null,
        TimeSpan gameTime = default)
    {
        var options = restored is not null
            ? baseOptions.WithSave(restored)
            : nextState is not null
                ? baseOptions with { State = nextState, InitialGameTime = gameTime }
                : baseOptions with { NarrativeMode = freeplay ? NarrativeProgressionMode.Freeplay : NarrativeProgressionMode.Tutorial };
        var session = GameSession.Create(options);

        var registry = CommandSetup.Create(session, terminal, hostRequests, saveManager, ExternalEditorStatus, settings);
        var dispatcher = new CommandDispatcher(registry, terminal, session.Narrative);
        var messages = new NarrativeMessageQueue(terminal);
        session.Narrative.MessagePublished += messages.Publish;
        var completion = new CompletionCatalog(
            registry,
            session.State,
            session.Services.Activities.Catalog,
            saveManager,
            session.Services.Factions.Catalog,
            session.Services.Augmentations.Catalog);
        terminal.SetCompletionProvider(completion);

        await session.StartAsync();

        // Initialize the completion catalog
        await session.GameThread.InvokeAsync(() =>
        {
            session.Narrative.Initialize();
            completion.Refresh();
            return Task.CompletedTask;
        });

        terminal.SetPrompt(BuildPrompt(session));

        // A loaded game picks up what the player was doing, in the background.
        if (session.State.Activity.Current is { } resumed)
        {
            terminal.WriteLine($"You were busy when this was saved: {resumed.Description}. It carries on in the background;");
            terminal.WriteLine("use 'focus' to take over or 'stop' to end it.");
        }

        // An activity that ends by itself (the player ran out of money) changes the prompt too.
        Action<ActivityEndInfo> activityEndedHandler =
            _ => terminal.SetPrompt(BuildPrompt(session));
        session.Services.Activities.ActivityEnded += activityEndedHandler;

        var autosave = new AutosaveService(saveManager, session, terminal, autosaveInterval);

        return new Game(session, dispatcher, completion, autosave, activityEndedHandler, messages);
    }

    private static void DetachActivityEndedHandler(Game game)
    {
        game.Session.Services.Activities.ActivityEnded -= game.ActivityEndedHandler;
    }

    private void WriteStartupMessage()
    {
        var clock = game!.Session.Clock;

        terminal.WriteLine("NullByte");
        terminal.WriteLine();
        terminal.WriteLine("Single-threaded simulation started.");
        terminal.WriteLine($"Game thread ready. Game time: {clock.Elapsed.TotalSeconds:F3}s");
        terminal.WriteLine();
        if (game!.Session.State.Narrative.IsFreeplay)
        {
            terminal.WriteLine("Type 'help' to see available commands ('debug' for other commands).");
            terminal.WriteLine("Tab completes commands and server names, Up/Down recalls earlier input.");
            terminal.WriteLine("The game autosaves every few minutes; 'save' and 'load' manage your own saves.");
        }
        else
        {
            terminal.WriteLine("SYSTEM initialization complete. Use 'status' to inspect your environment.");
        }
        terminal.WriteLine();
    }

    private static string BuildPrompt(GameSession session)
    {
        var state = session.State;
        var player = state.Player;
        var directory = player.CurrentDirectory.Length > 0 ? ":/" + player.CurrentDirectory : "";

        var activity = state.Activity.Current is { } current ? $"[{ActivityFormatter.PromptTag(current)}] " : "";

        return $"{activity}root@{state.Network.GetServer(player.CurrentServerId).Hostname}{directory} $ ";
    }
}
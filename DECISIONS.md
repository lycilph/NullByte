# NullByte Architecture Decisions

This is a lightweight record of decisions that are important enough to preserve. It is intentionally not a formal ADR system.

The rules themselves are stated in `ARCHITECTURE.md`; this file records why they exist.

## 1. Core owns gameplay rules

**Decision:** Gameplay rules live in `NullByte.Core`, primarily in domain services, formulas and systems.

**Why:** Console commands, scripts and the external editor must behave consistently. Duplicating rules in adapters makes balance changes and bug fixes unreliable.

**Consequence:** New interfaces should normally adapt existing Core behavior rather than implement it again.

## 2. Mutable game state has one owner

**Decision:** The game thread owns mutable gameplay state.

**Why:** A single ownership model is simpler and more deterministic than locking arbitrary parts of the domain.

**Consequence:** External requests must cross the game-thread boundary. Do not introduce locks merely to make concurrent access appear safe.

## 3. Game time is scheduler-controlled

**Decision:** Long-running gameplay uses the game clock and scheduler.

**Why:** Real-time waits block threads and make tests slow and nondeterministic.

**Consequence:** Use `IGameClock`, `FakeGameClock` and `GameScheduler` instead of `Thread.Sleep` or synchronous waits for gameplay timing.

## 4. Activities share one lifecycle

**Decision:** Study/training, jobs and crimes use the same activity lifecycle, including focused/background modes.

**Why:** They are variations of the same player-facing concept: an activity consumes time and eventually resolves.

**Consequence:** New comparable activities should reuse the existing model, persistence and scheduling.

## 5. Script API delegates to Core

**Decision:** The C# scripting API is an adapter over Core services.

**Why:** Scripts should expose gameplay capabilities without becoming a second gameplay engine.

**Consequence:** If a script function needs a new rule, add the rule to Core first, then expose it through the API.

## 6. VFS is authoritative

**Decision:** Player files and folders live in the game's virtual filesystem.

**Why:** The same files must be accessible from the console, scripts and external editor.

**Consequence:** File operations should use the VFS/path abstractions rather than maintaining separate editor or console file stores.

## 7. Editor integration is optional infrastructure

**Decision:** The external editor is an adapter around the game rather than a required part of the Core runtime.

**Why:** The game must remain playable without VS Code or another external editor.

**Consequence:** Editor availability/status is exposed through a narrow interface and editor-specific code stays outside gameplay logic.

## 8. Host owns session replacement

**Decision:** Load/reset/shutdown are host-level operations represented as requests.

**Why:** Replacing the active GameSession while a command is still executing against it can cause self-disposal and stale subscriptions.

**Consequence:** Commands request lifecycle changes; GameHost performs them at a safe boundary.

## 9. Persistence uses explicit migrations

**Decision:** Save formats are versioned and migrated explicitly between versions.

**Why:** A save file is a long-lived compatibility boundary.

**Consequence:** Schema changes should add a migration and tests, rather than silently changing the interpretation of old saves.

## 10. Running scripts keep their compiled snapshot

**Decision:** A running script executes the compiled source snapshot from when it started.

**Why:** Editing a file should not mutate already-running code underneath a process.

**Consequence:** Source edits affect the next compilation/start, while current processes remain stable.

## 11. Background activities trade reward for availability

**Decision:** Background activities remain available while the console is usable, but receive a 20% reward penalty.

**Why:** This creates a clear trade-off between uninterrupted focused play and keeping the rest of the game accessible.

**Consequence:** New activity implementations should use the same distinction unless there is a deliberate design reason not to.

## 12. Project documentation stays compact

**Decision:** Maintain a small set of focused architecture/development documents rather than a generated dump of the entire codebase.

**Why:** The repository itself is the source of truth. Documentation should provide navigation, constraints and rationale without duplicating implementation details.

**Consequence:** Update documentation when structure or important decisions change, but prefer targeted source inspection for implementation details.

## 13. Facility experience bonuses apply only to paid courses

**Decision:** A course with a zero per-second cost does not receive a training facility's experience multiplier. Paid courses continue to receive it. Global class-experience balance and focused/background reward factors apply to both.

**Why:** Higher-tier facilities are a paid progression upgrade with better rewards. Applying their experience bonus to free courses would let players bypass that progression advantage without paying for the course.

**Consequence:** Enforce this rule in Core's activity-rate calculation so every client and activity entry point observes the same behavior. Free courses remain available at higher-tier facilities, but their facility experience multiplier is treated as 1.

## 14. Script execution uses a practical sandbox, not hardened isolation

**Decision:** Player scripts receive compile-time restrictions and runtime failure containment, but execute in-process without a hard execution-time limit or operating-system isolation.

**Why:** The goal is to prevent common mistakes and ordinary attempts to access the host environment without introducing the complexity and overhead of a hardened sandbox. The game is a hobby project, not a platform for executing hostile code.

**Consequence:** Keep the reference allow-list, banned-API diagnostics, blocking-call checks, cooperative-loop guard and process-failure cleanup as defense-in-depth guardrails. Document their limitations clearly. Do not describe the scripting runtime as safe for determined attackers or arbitrary untrusted code.

**Runtime guard:** The M12 investigation into an instruction-count or time-budget guard concluded that none is added. Injecting checks into player code adds overhead and complexity, and a guard that cannot interrupt arbitrary synchronous code gives a false sense of safety. The compile-time loop rule and cooperative cancellation are the accepted protection; memory and stack exhaustion are documented limitations.

## 15. The loop guard targets unbounded loops

**Decision:** `NB1009` rejects only loops that have no built-in end (`while`, `do`, and `for` without a condition or with a constant-true condition) unless they contain a real yield point. `foreach` loops and `for` loops with a condition are allowed without an `await`.

**Why:** The goal is to stop a script from freezing the single game thread. Rejecting every loop would also reject ordinary code such as `foreach (var host in nb.Scan())` and synchronous helper methods in libraries, which makes the language feel broken without making the game meaningfully safer. An `await` of an already-completed task does not yield, so it does not count.

**Consequence:** The check stays syntactic and is a guardrail, not a termination proof; its limits are listed in `ARCHITECTURE.md`. If playtesting shows that bounded-looking loops freeze the game in practice, tighten the rule rather than adding a runtime guard.

## 16. Scripts may use only the nb API from NullByte.Core

**Decision:** Scripts compile against the whole `NullByte.Core` assembly, but the security analyzer bans every Core namespace and the concrete API and service types except `NullByte.Core.Scripting`, the `INullByteApi` interfaces and the result types in `NullByte.Core.Services`.

**Why:** Splitting the script API into its own assembly would be cleaner but is a larger change than the sandbox milestone warrants. The ban list gives the same compile-time result for now.

**Consequence:** When a new Core namespace or service type is added, decide whether scripts need it and extend the banned list otherwise. Moving the script-facing API into a dedicated assembly would remove this maintenance step.



## 17. Server identity is separate from hostname

**Decision:** Every server has an immutable `ServerId`; the hostname is a mutable player-facing name. Internal relationships use IDs, while terminal and scripting interfaces continue to accept hostnames.

**Why:** Cloud servers need to be renameable without breaking network topology, running processes, files or other relationships. Keeping identity separate from naming also avoids spreading hostname-to-hostname migration logic through the domain.

**Consequence:** A rename updates hostname indexes/lookups but never changes the server's identity. New internal references should use `ServerId`; hostname resolution belongs at player-facing boundaries.

## 18. Narrative messages are shown after normal output

**Decision:** The console host holds narrative messages that are published while a command is running (including inside a focused activity panel) and writes them, in publish order and after a blank line, when the command has finished. With no command running a message is written at once.

**Why:** A message in the middle of a command's own output interrupts it and, inside a live panel, can be lost. The coordinator cannot know what the host is drawing, so the decision belongs to the host.

**Consequence:** Core keeps publishing messages in order and unlocks take effect when the event happens, but a message can be shown a little later than the unlock. Other hosts need to make the same decision for themselves.

## 19. The SYSTEM channel is one content model with topics and scenes

**Decision:** Conversations with SYSTEM are authored as nodes, replies and conditions in `DialogueCatalog`, run by a host-neutral `DialogueService`. Topics are asked by the player; scenes are started by SYSTEM, announced by a one-line message and left pending until the player opens the `system` command. Choices are persisted (save version 10) only when a conversation ends, and later content may refer back to them.

**Why:** A flat topic list alone gives no choices that matter, and scenes alone only happen at set moments and are hard to ignore. One model for both keeps the content in one place. Choices never have mechanical effects, so the story cannot punish or reward a play style.

**Consequence:** The earlier rule against a branching-dialogue framework no longer applies; `NARRATIVE.md` says what is still out of scope. The `NullByte.Core.Narrative` namespace is banned for scripts, like the other Core internals (decision 16).

## 20. Cloud servers are unlocked by the first botnet node

**Decision:** The first successful botnet node purchase unlocks the cloud capabilities. The first script no longer does.

**Why:** Cloud servers cost far more than botnet nodes, so the botnet is the natural step before them, and the first botnet message is a good place to introduce the idea of unowned hosts and a missing policy.

**Consequence:** Saves that are past the first script keep the cloud capabilities they already have. A player in a Tutorial game can no longer reach cloud servers without buying a botnet node first.

## 21. The console terminal is split by responsibility, with requests as the only way in

**Decision:** `ThreadSafeConsoleTerminal` only turns calls into `TerminalRequest`s and runs the UI loop. State, line editing, output history, full-screen handling and drawing live in their own internal types, and `System.Console` is reached only through `ITerminalConsole`.

**Why:** The class had grown to about a thousand lines mixing threading, key handling, state and drawing, and none of it could be tested without a real console. A central request switch also silently ignored any request type that was not listed.

**Consequence:** The public API of `ThreadSafeConsoleTerminal` and `IGameTerminal` is unchanged. New terminal features add a request record and, where needed, a small state or renderer change. Multi-line messages are posted as one request so another thread's output cannot interleave with them. `SetCompletionProvider` is now applied on the UI loop like every other change.

## 22. The nano-style editor is a mode of the terminal, not a second console owner

**Decision:** The editor behind the `edit` command is `TextEditor` (modal state) and `TextBuffer` (text, cursor, scroll), driven by the terminal UI loop and drawn by `TerminalRenderer`. The command calls `IGameTerminal.EditTextAsync` and awaits the text to keep. `NanoEditor`, `SuspendProcessing` and `ResumeProcessing` are removed.

**Why:** The old editor suspended the terminal, waited 50 ms for its last frame to finish, then took over `System.Console` on a worker thread with its own key loop and ANSI drawing. That meant two code paths owned the console, the 50 ms wait was a race guard, and none of it could be tested.

**Consequence:** The UI loop stays the only reader of the keyboard and the only writer to the console. The editor is tested with `FakeTerminalConsole`. Shortcut hints are drawn as plain rows (no inverse highlight on the key names), and the header and status rows are inverted bars. Requests still queued when the terminal stops are discarded, so an open or pending editor is canceled instead of leaving the command waiting.

## 17. Programs are persistent player-owned capabilities

**Decision:** Programs are represented by stable IDs owned by the player. A static Core catalog defines available programs, and a Core service handles acquisition. Program ownership is separate from narrative capabilities and may be required alongside narrative progression to access a feature.

**Why:** Programs can unlock interfaces, perform server operations or provide monitoring without forcing all of them into one execution model. Keeping ownership separate also avoids Freeplay's narrative-capability bypass granting every purchased program automatically.

**Consequence:** Do not introduce a generic inventory, dynamic plugin loading or a generic marketplace until concrete gameplay needs justify them. Program-specific operations remain in the relevant Core services.

## 23. Augmentations are multipliers collected once per session

**Decision:** Installed augmentations change the game only through `ModifierKind` multipliers. `PlayerModifiers` is built when a session starts and given to `FormulaSet`; formulas apply it next to the balance multipliers. Queued (bought) augmentations have no effect.

**Why:** Installing augmentations replaces the session, so the multipliers cannot change while a game runs. Collecting them once keeps formulas free of player state and keeps the effect of an augmentation in one place.

**Consequence:** A new effect is a new `ModifierKind`, applied in the formula that owns the calculation, and data in `augmentations.json`.

## 24. Installing augmentations replaces the session through the host

**Decision:** `install --confirm` builds the next run's `GameState` on the game thread (`PrestigeService.CreateNextState`) and sends it to the host in `HostRequest.Install`. The host disposes the old session, starts a new one from that state and saves it at once. Carried over: installed augmentations, favor, narrative state, owned programs and home files. Everything else starts over.

**Why:** It follows decision 8 and reuses session replacement for reset and load, instead of resetting live objects in place.

**Consequence:** Company reputation is not turned into favor; only faction reputation is. BitNodes and source files are not implemented.

## 25. Ports are server data opened by purchased programs; nuking needs enough of them open

**Decision:** A server has a fixed set of exposed ports and a count of ports that must be open before `nuke` works. Each port kind is opened by its own dark-web program (`brute-ssh`, `ftp-crack`, `relay-smtp`, `http-worm`, `sql-inject`). The count is what matters, so a server that exposes more ports than it requires can be opened with whichever programs the player has. Opening a port is instant and needs no hacking level. Open ports are persisted on the server (save version 13).

**Why:** It gives the dark-web programs a purpose and paces the network without new activities or timers. Keeping the rule in `ServerActions` follows decision 17 (program-specific operations stay in Core services) and keeps console and scripts consistent.

**Consequence:** `Server.TryGainRootAccess` still checks only the hacking level; the port rule lives in `ServerActions.Nuke`, so simulations that call `TryGainRootAccess` directly do not model ports. Prices and per-server ports are starting values to be playtested.

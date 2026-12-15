# NullByte: Game Design Document

Version 0.1, first iteration (console), with a later WPF + AvalonEdit front end.

## 1. Vision

NullByte is a text-driven incremental game where the player grows a passive income stream (botnet) and then automates the rest of the economy by writing C# scripts against a small game API (the `nb` object), compiled at runtime with Roslyn. Manual commands and scripts use the same underlying actions, so everything a script can do the player can also do by hand, only slower.

The central fantasy is the same as Bitburner: you start by typing commands, get bored, write a script, then write a better one.

### Pillars

1. **Scripting is the game.** Progress comes from writing better programs, not clicking faster.
2. **Same rules for hand and script.** Hack, grow and weaken are one implementation, called from the console or from `nb`.
3. **Deterministic, single-threaded simulation.** All game state is touched from exactly one thread, driven by a custom synchronization context. No locks in game code.
4. **Start small, grow later.** The first iteration is deliberately narrow, but the architecture must not block factions, augmentations, a UI, saving and so on.

## 2. Scope of the first iteration

### In scope

- A player with money and a hacking level (with XP).
- Botnet: buy nodes, upgrade level, RAM and cores, generate passive income.
- A small hand-authored network of servers (home plus roughly 10 to 15), each with hacking requirement, security, money and growth.
- Server actions: `scan`, `connect`, `nuke` (gain root), `hack`, `grow`, `weaken`, with variable duration and thread count.
- A full-screen network map showing discovered servers and their connections. The `network` command opens or refreshes it, Ctrl+M invokes the same command, and the initial view focuses the server the player is currently connected to.
- Scripts: write, compile, run, kill and list scripts, with RAM cost, threads and arguments, and reusable libraries through `#include`.
- Home RAM as the limiting resource for scripts.
- Purchased cloud servers with configurable RAM tiers, allowing scripts to run on additional infrastructure.
- A console that blocks input while a manual hack/grow/weaken runs.
- Save, load and starting a completely new game through a confirmed reset command (late milestone).

### Out of scope (for now)

Factions, augmentations, programs and port opening (we may simplify to "nuke needs hacking level only"), offline progress, stock market, corporations, Bladeburner, Sleeves, Gangs, Stanek, Singularity API, multiplayer, and a GUI.

## 3. Core mechanics

The exact numbers below follow Bitburner as far as I remember them and are **starting values to verify against the Bitburner source and wiki** in milestone M2. They live in one `Formulas` class and one `Balance` config so they are easy to correct and tune.

### 3.1 Player

| Field | Notes |
| --- | --- |
| Money | Current player money, represented as a `double` |
| Skills | Each skill has accumulated experience; its level is derived from that experience |
| Hacking experience | Gained from successful hack, grow and weaken |
| Home | A server with RAM that bounds script capacity |

The player scripting API exposes this information through `nb.Player`:

- `nb.Player.Money` returns the player's current money.
- `nb.Player.Skills` exposes the player's skills: `Hacking`, `Strength`, `Defense`, `Dexterity`, `Agility` and `Charisma`.
- Each skill exposes `Experience` and `Level`. Experience is the accumulated value; level is calculated from the skill's experience using the game's skill formulas.

For example, `nb.Player.Skills.Hacking.Level` returns the player's current hacking level, and `nb.Player.Skills.Hacking.Experience` returns the underlying experience. The same properties are available for every listed skill.

### 3.2 Server

| Field | Meaning |
| --- | --- |
| Name / hostname | Unique id |
| Neighbors | Connections for `scan` and `connect` |
| RequiredHackingSkill | Minimum skill to hack |
| MaxMoney, MoneyAvailable | Hack takes money, grow adds it |
| MinSecurity, Security | Hack and grow raise it, weaken lowers it |
| GrowthParam | Server growth rate factor |
| MaxRam, UsedRam | Capacity for running scripts |
| HasRoot | Set by `nuke` |

### 3.3 Actions

Each action has a duration, a success rule and an effect, and applies per thread.

- **Hack**: success chance depends on skill, requirement and security. On success it steals a percentage of current money. Raises security by about 0.002 per thread.
- **Grow**: multiplies money by a growth factor based on threads, server growth and security. Raises security by about 0.004 per thread.
- **Weaken**: lowers security by about 0.05 per thread.
- **Durations**: hack time is derived from requirement, security and skill; grow is about 3.2 times and weaken about 4 times the hack time.
- **XP**: all three give hacking XP, scaled by server difficulty.

Key property for gameplay: durations are long enough that waiting is felt, which is what motivates scripting.

### 3.4 Botnet (hacknet in bitburner)

A node has level, RAM and cores. Production per second is roughly `level * 1.5 * 1.035^(ram - 1) * (cores + 5) / 6`, times a global multiplier. Costs grow geometrically per purchase, with separate base costs and growth factors for new node, level, RAM and core. Caps: level 200, RAM 64, cores 16. All values are initial tunables.

Botnet accrues in game time, on the same simulation clock as everything else.

### 3.5 Scripts and RAM

- A script is a C# source file (by convention with the `.cx` extension) stored in the game's virtual file system (kept in memory and saved to JSON; no real disk access for scripts).
- Files live in folders. A file name is a path such as `tools/net/scan.cx`, relative to the server root; `/tools/a.cx` and `tools/a.cx` are the same file. Scripts refer to other scripts and files by such paths. The rules are in 4.9.
- The console has a current directory (`cd`, `pwd`) that its commands resolve paths against. Scripts always use paths from the server root, so they behave the same wherever the player is.
- Each script has a static RAM cost: a base cost plus the sum of costs for each distinct `nb` method it calls, found by analyzing the code with Roslyn's semantic model.
- Running a script with `t` threads costs `ram * t`. It must fit in the target server's free RAM.
- Scripts run as processes (PID, name, args, threads, host) and can be listed and killed.
- A script can include other scripts as libraries with `#include "<file>"`, so the player can build reusable code over time (3.5.2).

### 3.5.1 Script shape

A script is a sequence of top-level statements. `nb` (the game API) and `args` (the script's arguments) are in scope without being declared:

```csharp
var target = args[0];
while (true)
{
    if (nb.GetServerSecurityLevel(target) > nb.GetServerMinSecurityLevel(target) + 5)
        await nb.Weaken(target);
    else if (nb.GetServerMoneyAvailable(target) < nb.GetServerMaxMoney(target) * 0.75)
        await nb.Grow(target);
    else
        await nb.Hack(target);
}
```

`using` lines go at the top, and type declarations can follow the statements. The compiler wraps the whole file in a generated class that implements `IScript` (`Task Run(INullByteApi nb, string[] args)`), so players never write an entry point. This is regular C# compiled with a wrapper, not Roslyn's script mode. A few default `using`s (`System`, `System.Collections.Generic`, `System.Linq`, `System.Threading`, `System.Threading.Tasks`) are added for the player, and diagnostics are mapped back to the player's own line numbers.

### 3.5.2 Includes and libraries

A script can pull in other scripts with an `#include` line. The included file is a library:

```csharp
// main.cx
#include "lib/net.cx"

var target = args[0];
await Net.WeakenTo(nb, target, 5);
```

```csharp
// lib/net.cx
using NullByte.Core.Scripting;

public static class Net
{
    public static async Task WeakenTo(INullByteApi nb, string target, double margin)
    {
        while (nb.GetServerSecurityLevel(target) > nb.GetServerMinSecurityLevel(target) + margin)
            await nb.Weaken(target);
    }
}
```

The rules:

- A library holds `using` lines and type declarations only, with no top-level statements. `nb` and `args` are not in scope there, so library methods take `nb` as a parameter, as above.
- The path is relative to the server root, like every script path (4.9). `#include "/lib/net.cx"` and `#include "lib/net.cx"` name the same file.
- Includes are read from the server the script runs on, when the script is compiled. `scp` does not copy a script's libraries: the player copies them too, or the script fails to compile with an "Include not found" error that names the file.
- A file is included once, however many files ask for it. Include cycles are errors, and includes can be nested up to 8 levels deep.
- Every included file counts in full towards the script's RAM: each distinct `nb` method called anywhere in the script or its libraries is counted once, whether or not the script calls the library function that uses it. Small, focused libraries therefore cost less.
- Types in libraries share one namespace with the script, so two files declaring the same type name conflict, which is a compile error.
- Errors name the file they are in, for example `lib/net.cx(7,12): error CS1061: ...`.
- Libraries are read when a script starts. Editing a library does not change processes that are already running.

The details are in 4.10.

### 3.5.3 Script restrictions

Scripts are ordinary C#, with a few rules that keep one script from freezing or escaping the game. They are enforced when the script compiles, and each breach is a normal compile error with a line and column. The design is in 4.13.

- **No host access.** Files, network, reflection, native interop, assembly loading, `Environment`, `Process`, threads, timers, `Task.Run` and similar are not available. A script talks to the game only through `nb`, and the game's own files only through `nb.Files`.
- **No blocking.** `Task.Wait`, `.Result`, `GetAwaiter().GetResult()` and wait handles are rejected; use `await`.
- **Loops that can run forever must yield.** A `while`, `do` or `for(;;)` loop needs an `await` in its body, for example `await nb.Sleep(...)` or `await nb.Hack(target)`. Awaiting something that is already complete (`Task.CompletedTask`) does not count. `foreach` loops and `for` loops with a condition need no `await`.
- **Only the `nb` API.** The game's internal types are not available even though they live in the same assembly.

## 4. Technical architecture

The technical architecture is maintained in `ARCHITECTURE.md` (project boundaries, runtime contract, game loop, persistence, terminal framework) and the source map in `CODEBASE.md`. Scripting, editor and include specifics are in `SCRIPT_OUTPUT_SPECIFICATION.md`, `EDITOR_SPECIFICATION.md` and the scripting sections of `ARCHITECTURE.md`/`CODEBASE.md`; the former console-era §4 subsections are superseded by those documents.

## 5. Milestones

Milestone scope and acceptance criteria are in `IMPLEMENTATION_PLAN.md`; current status is in `ROADMAP.md`. The former console-era milestone list is superseded by those documents.

## 6. After the first playable

- **WPF host**: terminal control, script editor with AvalonEdit, Roslyn-powered completion and diagnostics (squiggles, reusing the language service from M8), file browser, status panels. Core and Scripting stay untouched; only a new `IGameHost` implementation is needed.
- **VS Code integration follow-ups**:
  - Full-range underlines for diagnostics (needs end positions on `ScriptDiagnostic`).
  - A `run` command in VS Code that runs the current script and shows its output.
  - A `ram` command in VS Code that checks the ram cost for the current script.
  - Opening vs code from within the game
- **Includes follow-ups**: re-check scripts when a library they include changes, let the editor supply the unsaved text of an open library, and count RAM only for the library code a script can reach if whole-file costs turn out too coarse.
- **Console follow-ups**: `scp -r` for copying folders, a recursive `ls`, and refreshing tab completion when files change outside the console (scripts, the editor).
- Factions, augmentations and a progression-reset loop that grants persistent bonuses. This is distinct from the M7 `reset --confirm` command, which starts a completely clean new game, but it may reuse the host-request and session-replacement architecture from 4.11.
- Port-opening programs and more servers.
- Stock market, offline progress.
- Script API versioning.

## 7. Testing strategy

- Unit tests for formulas and invariants with fixed values.
- Deterministic simulation tests: fake clock, seeded RNG, scripted scenarios.
- Compile pipeline tests with good and bad scripts.
- Console tests with scripted input and captured output.
- Thread-affinity assertions: a debug check in game-state setters that the current thread is the game thread.
- File system tests: path rules, folder operations, change events, file times and restoring, with a manual clock.
- Save tests: round trips including empty folders, migrations from every older version, damaged saves refused, and a golden file that guards the format.
- Reset request model tests: each `HostRequest` variant carries only its required data, and invalid load slots are rejected.
- Host request mailbox tests: an empty take returns null; request then take returns the same instance exactly once; a second pending request is rejected; take frees the slot for reuse; and two concurrent producers result in exactly one accepted request.
- Reset command tests through the real dispatcher: `reset` warns without submitting a request, `reset --confirm` submits `HostRequest.Reset`, and invalid arguments do not submit a request.
- Save deletion tests: deleting a slot removes its primary file and backup, is idempotent when the slot does not exist, honors cancellation and does not affect other slots.
- Persistence concurrency tests: save and delete operations use the same `SaveManager` gate, so deletion cannot race an autosave write.
- Game host reset tests: successful reset replaces the session with fresh state, removes autosave, preserves named saves, raises `SessionChanged` and leaves the new game running.
- Reset failure tests: if autosave deletion fails, the original session and its state remain active, no session-change notification is raised, terminal input is restored and autosaving resumes.
- Command tests through the real dispatcher with a recording terminal, including relative paths and the current directory.
- Path resolution and tab completion tests: the resolver, the current directory state (including its resets), and the completion engine against hand-made snapshots.
- Editor protocol tests that send requests through the file service against a real game state.
- Include tests: the resolver (order, include once, cycles, depth, missing and malformed includes, directives inside strings and comments), compilation with includes (file and line of errors in libraries, unchanged line numbers, library shape, a library compiled on its own), RAM across files (counted once, whole-file cost, nested includes), and the language service with includes (completion, hover, signature help, definition).

- Sandbox tests: banned namespaces, types and members (including reflection workarounds and game internals), blocking APIs, loops with and without yield points (including awaits of completed tasks, `await foreach` and nested functions), one diagnostic per banned usage, scripts that merely mention a banned namespace, failing scripts (state, RAM release, next script can start) and throwing lifecycle observers.

- Configuration parser tests cover every supported switch, all options together, missing values, unknown arguments, invalid numeric syntax, invariant numeric parsing, repeated values and the exclusivity of `--write-default-settings`.
- Settings validation tests cover defaults, null nested settings, empty paths, editor port boundaries, non-positive and non-finite game-speed values, and aggregation of multiple errors.
- Settings file tests use isolated temporary directories and cover absent files, valid and partial JSON, comments, trailing commas, malformed JSON, camel-case default-file output and refusal to overwrite an existing file.
- Settings composition tests cover defaults, JSON values, CLI precedence, preservation of non-overridden file values, launch-only flags, validation before and after merging, and the fact that `--write-default-settings` does not load an existing file.

## 8. Open questions (resolved)

1. **Money type**: `double`, with formulas isolated so it can change. Decided.
2. **Script surface**: top-level statements with implicit `nb` and `args`, wrapped by the compiler into a generated class (changed from the original plan of a class with `Main`). Decided.
3. **Typing during a blocking command**: the input is discarded, not buffered. Decided.
4. **Real-time versus game-time ratio**: 1 to 1 initially, with a speed multiplier in the config. Decided.
5. **Target framework**: .NET 10. Decided.
6. **Network authoring format**: a JSON data file. Decided.
7. **Includes**: `#include "path"` with root-relative paths, resolved on the server the script runs on; a missing include is a plain error and `scp` does not copy libraries; libraries hold usings and type declarations only and take `nb` as a parameter (no ambient `nb`); each file is included once, cycles are errors, nesting is limited to 8 levels; RAM counts every included file in full. Decided.
8. **Host lifecycle requests**: shutdown, load and reset use a closed `HostRequest` hierarchy and one host-owned, atomic, single-slot `HostRequestMailbox`. Concurrent requests do not queue; exactly one is accepted and a second pending request is rejected. Decided.
9. **Application settings**: optional `settings.json` beside the executable, with defaults overridden first by JSON and then by CLI; settings are immutable during a run, validated centrally and kept outside saved game state. `--new` and `--write-default-settings` remain launch-only instructions. The default writer refuses to overwrite an existing file. Environment variables and live reload are out of scope. Decided.

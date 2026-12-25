# M8 — Gameplay flows

**Status:** Draft for review  
**Branch:** `feature/visual-architecture-documentation`

This milestone follows the principal player actions from their terminal command entry points into Core commands and queries, through validation and state changes, and out through operation completion, events and published views. It focuses on the current implementation rather than describing intended gameplay rules.

The common execution boundary is the M5 game loop: Presentation submits typed commands/queries through `IGame`; `GameRuntime` serializes them onto the game-owner thread; `GameEngine` handles them against its mutable `GameState`; the runtime commits an immutable view and event batch. Timed work is advanced by the fixed-step simulation rather than by terminal command handlers.

## 1. Network discovery and navigation

The network flow has three distinct actions:

- **Scan** discovers only the servers directly connected to the player's current server.
- **Connect** changes the current server, but requires the remote-connect unlock, prior discovery and direct adjacency unless the target already has a backdoor.
- **Home** returns to the home server and resets the current directory. It does not require discovery or the remote-connect unlock.

```mermaid
flowchart TD
    Player([Player]) --> Scan["scan"]
    Scan --> SendScan["NetworkCommands.ScanAsync"]
    SendScan --> ScanCommand["ScanCommand via IGame.SendAsync"]
    ScanCommand --> Engine["GameEngine.Handle(ScanCommand)"]
    Engine --> Neighbors["Read connected neighbors of current server"]
    Neighbors --> Discover["PlayerState.Discover(each neighbor)"]
    Discover --> Changed{"Any newly discovered?"}
    Changed -->|yes| Event["Emit ServersDiscovered"]
    Changed -->|no| Result["Return ScanResult"]
    Event --> Result
    Result --> Format["Terminal displays neighbors and new discoveries"]

    Player --> Connect["connect <server>"]
    Connect --> SendConnect["ConnectCommand via IGame.SendAsync"]
    SendConnect --> Validate["Remote-connect unlock, known target, not current, discovered"]
    Validate --> Adjacent{"Adjacent or target has backdoor?"}
    Adjacent -->|no| Reject["Rejected: server-not-adjacent"]
    Adjacent -->|yes| Move["Set Player.CurrentServer; clear CurrentDirectory"]
    Move --> Connected["Emit ServerConnected"]
    Connected --> Publish["Commit and publish view/events"]
    Reject --> Publish
```

A scan is immediate: it reads the current server's graph neighbors, adds each to the player's discovered-server set and emits `ServersDiscovered` only when at least one new server is found. The returned `ScanResult` contains the current server, all neighbors and the newly discovered subset.

The terminal command descriptor gates `connect` on the remote-connect unlock for command completion/availability, and Core independently validates the unlock. The Core handler also validates the target, rejects connecting to the current server, requires discovery and checks adjacency. A backdoor is the explicit exception to adjacency. On success Core changes the player's current server and clears the current directory before emitting `ServerConnected`.

`home` is a separate command. It moves to the home server if needed, emits `ServerConnected`, and clears the current directory. If already home but inside a directory, it only clears the directory and emits `WorkingDirectoryChanged`.

### Analyze is a timed inspection

`analyze [server]` accepts the current server by default or a named server. Core rejects an unknown or undiscovered target, then starts an `Analyze` operation owned by the initiating actor. The terminal uses the shared `OperationWaiter` to await the matching `AnalyzeCompleted` event; the result includes access/backdoor state, ports, money, security, hacking-level requirement, growth, difficulty and RAM. This is not a direct synchronous query.

## 2. Root access and timed hacking operations

Root access and hacking operations are related but separate stages. `nuke` is an immediate command; `hack`, `grow`, `weaken`, `backdoor` and `analyze` create timed operations that are resolved during simulation.

```mermaid
flowchart TD
    Current["Current server"] --> Nuke["nuke"]
    Nuke --> NukeChecks["Hackable server; not already rooted; hacking level; required open ports"]
    NukeChecks -->|reject| NukeRejected["CommandResult rejected"]
    NukeChecks -->|pass| Root["GrantRootAccess()"]
    Root --> RootEvent["Emit RootAccessGranted"]

    Current --> Timed["hack / grow / weaken / backdoor / analyze"]
    Timed --> Checks["Operation-specific validation"]
    Checks -->|reject| TimedRejected["CommandResult rejected"]
    Checks -->|pass| Start["OperationsState.Start(type, target, threads, duration, actor)"]
    Start --> Active["Operation appears in GameView.Operations"]
    Active --> Tick["GameEngine.AdvanceSimulation(fixedStep)"]
    Tick --> Complete{"Operation duration elapsed?"}
    Complete -->|no| Active
    Complete -->|yes| Remove["Remove active operation"]
    Remove --> Resolve["ResolveHack / ResolveGrow / ResolveWeaken / ResolveBackdoor / ResolveAnalyze"]
    Resolve --> Effects["Mutate server/player/faction state as applicable"]
    Effects --> Events["Emit operation completion and related gameplay events"]
```

The current validation differs by operation:

| Action | Core checks before starting |
|---|---|
| `nuke` | Server is hackable, not already rooted, player hacking level meets server requirement, and open-port count meets required count. |
| `hack` | Thread count 1–1024, server is hackable, root access, and required hacking level. |
| `grow` | Thread count 1–1024, root access, and server has money/difficulty/growth values that permit growth. |
| `weaken` | Thread count 1–1024, root access, and server is hackable. |
| `backdoor` | No existing backdoor, root access, hackable server, and required hacking level. |
| `analyze` | Target exists and has been discovered; no root access is required. |

The asymmetry is intentional documentation of the current handlers: grow and weaken do not currently repeat the hacking-level check used by hack and backdoor.

When an operation completes, `AdvanceOperations` removes it from `OperationsState` before calling its resolver. Hack resolution calculates chance and rewards, consumes deterministic random state, changes server money and player experience/money according to the outcome, and emits completion events. Grow changes server money; weaken changes server security; backdoor marks the server as backdoored and emits its completion event; analyze emits a snapshot-like result event. The operation owner is retained so cancellation can be scoped to the actor.

`cancel [id]` and `cancel` send `CancelOperationCommand` or `CancelOwnedOperationsCommand`. Core only permits removal of operations owned by the supplied actor. Removal emits `OperationCanceled`. The `ops` terminal command reads the current immutable operations view rather than submitting a command.

## 3. Programs and opening ports

Programs form a two-step progression path: purchase an opener, then use it to open a supported port on the current server. Root access is still a separate requirement for hacking operations.

```mermaid
sequenceDiagram
    participant Player
    participant Terminal as ProgramCommands
    participant Game as IGame / GameRuntime
    participant Engine as GameEngine
    participant State as GameState

    Player->>Terminal: programs
    Terminal->>Game: Query GetProgramCatalogQuery
    Game->>Engine: Execute query
    Engine->>State: Read content, owned programs and player money
    Engine-->>Terminal: ProgramCatalogView with availability
    Terminal-->>Player: List offers, effects and availability

    Player->>Terminal: programs buy <program>
    Terminal->>Game: Query catalog and resolve offer
    Terminal->>Game: Send PurchaseProgramCommand
    Game->>Engine: Handle purchase
    Engine->>State: Validate availability/effects
    alt Available
        Engine->>State: Deduct player money; add owned program
        Engine->>State: Emit ProgramPurchased
        Engine-->>Terminal: Purchase result
    else Not available
        Engine-->>Terminal: Rejected result
    end

    Player->>Terminal: openport <port>
    Terminal->>Game: Send OpenServerPortCommand
    Game->>Engine: Handle open-port command
    Engine->>State: Validate supported, unopened port and owned opener
    alt Valid
        Engine->>State: Mark port open
        Engine->>State: Emit ServerPortOpened
        Engine-->>Terminal: OpenServerPortResult
    else Invalid
        Engine-->>Terminal: Rejected result
    end
```

The program catalog is a query projection of content definitions plus current ownership and player money. Purchase validation is repeated in Core: the definition must exist, be available, not already owned, affordable, and contain valid effects. On success Core deducts player money, adds the program ID to `ProgramState` and emits `ProgramPurchased`.

Opening a port validates the enum value, whether the current server supports the port, whether it is already open, and whether the player owns a program whose effect opens that port. Success mutates the current server and emits `ServerPortOpened`. `nuke` then checks the total number of open ports against that server's required count.

## 4. Activities: study, company, faction and crime

Activities are a single active slot in `ActivitiesState`. Starting a new activity is rejected while another is active. The terminal queries the activity catalog to display choices, then sends a typed start command. The game loop advances the active activity once per fixed simulation step.

```mermaid
flowchart TD
    Player([Player]) --> Choice["study / company / crime / faction work"]
    Choice --> Catalog["GetActivityCatalogQuery where required"]
    Catalog --> Offer["Presentation resolves selected content definition"]
    Offer --> Start["Send typed start command"]
    Start --> Validate["GameEngine validates definition, prerequisites and activity slot"]
    Validate -->|rejected| Error["Return rejection; no activity starts"]
    Validate -->|accepted| State["ActivitiesState.Start..."]
    State --> Started["Emit ActivityStarted"]
    Started --> Tick["AdvanceActivity(fixedStep)"]
    Tick --> Kind{"Activity kind"}
    Kind --> Study["Study: spend money; gain skill experience"]
    Kind --> Company["Company work: salary, reputation, experience; rank promotion"]
    Kind --> Faction["Faction work: faction reputation and hacking experience"]
    Kind --> Crime["Crime: advance attempt and resolve its outcome"]
    Study --> Award["AwardSkillExperience"]
    Company --> Award
    Faction --> Award
    Crime --> Award
    Award --> Publish["Commit view and emitted events"]
    Error --> Publish
```

The implemented activity types are:

- **Study:** `StartStudyCommand` validates the course and selected/cheapest allowed facility, then checks that the player can afford the initial one-second cost. Each fixed step charges the calculated cost and awards experience using course, facility, activity mode and augmentation modifiers. If the player cannot afford the next step, the activity stops with `InsufficientFunds`.
- **Company work:** applying for a company immediately employs the player at its entry rank and emits `CompanyHired`. Starting work requires employment and an idle activity slot. Each step awards salary, company reputation and skill experience. Core checks rank requirements and can promote the player during advancement, emitting `CompanyPromoted`.
- **Faction work:** joining a faction requires a valid invitation and no conflicting enemy membership. Starting work requires membership and a supported work kind; currently only hacking faction work is available. Each step awards faction reputation and hacking experience.
- **Crime:** starting requires a known crime and an idle activity slot. Its attempt advances through simulation and resolves according to the crime definition and current modifiers.
- **Mode:** `SetActivityModeCommand` switches an active activity between focused and background modes. The formulas use the mode when calculating activity rewards; it does not create a second activity.

`stop` sends `StopActivityCommand`, which clears the active slot and emits `ActivityStopped`. `activity` reads the current published activity and formats its kind-specific details. Unlike timed operations, activities are advanced by `AdvanceActivity` as part of the ordinary simulation and do not use `OperationWaiter`.

## 5. Purchasing hardware and augmentations

Purchases share the same high-level pattern—query an offer catalog, then send a purchase command—but have different ownership and progression semantics.

### Hardware

Hardware purchase is gated by the `HardwareCommand` unlock. Core validates the hardware definition, availability, prerequisites, affordability and effect definitions. On success it deducts player money, records ownership according to the definition's `HardwareOwnershipScope`, and emits `HardwarePurchased`. Gameplay unlock effects are granted to Chronicle state with permanent or run lifetime based on ownership scope, and newly granted unlocks emit `UnlockGranted`. Presentation-only effects are represented in the definition but are not applied by this Core handler.

```mermaid
flowchart TD
    Query["GetHardwareCatalogQuery"] --> Catalog["Hardware offers + availability"]
    Player["Player selects hardware"] --> Purchase["PurchaseHardwareCommand"]
    Purchase --> Gate["HardwareCommand unlock + definition + prerequisites + money + valid effects"]
    Gate -->|reject| Rejected["Rejected; no purchase"]
    Gate -->|pass| Deduct["Deduct player money"]
    Deduct --> Ownership["Add hardware with ownership scope"]
    Ownership --> Event["Emit HardwarePurchased"]
    Event --> Effects{"Gameplay unlock effect?"}
    Effects -->|yes| Grant["ChronicleState.Grant(permanent or run)"]
    Grant --> UnlockEvent["Emit UnlockGranted if newly unlocked"]
    Effects -->|presentation-only| PresentationEffect["No Core state change in this handler"]
```

### Augmentations and prestige

Augmentation purchase requires a seller among the player's joined factions (or a requested joined faction that sells the item), sufficient faction reputation, money and prerequisites. Price and reputation requirements account for installed and queued levels. A successful purchase deducts player money, adds the augmentation to the queue and emits `AugmentationPurchased`; it does not immediately apply the effects.

Installing queued augmentations is the prestige boundary. Core rejects an empty queue; otherwise `RunReset.Prestige` creates the replacement run state and returns the events to emit. The engine swaps its state to the reset state, emits those events and returns the installation result. The exact preserved/reset fields are covered separately by the state and persistence documentation; this diagram focuses on the player action boundary.

```mermaid
flowchart TD
    Catalog["GetAugmentationCatalogQuery"] --> Offers["Price, seller, reputation, prerequisites, installed/queued levels"]
    Player["Player chooses augmentation"] --> Buy["PurchaseAugmentationCommand"]
    Buy --> Seller["Resolve seller from joined factions"]
    Seller --> Requirements["Check prerequisites, reputation, funds and availability"]
    Requirements -->|reject| Rejected["Rejected; queue and money unchanged"]
    Requirements -->|pass| Queue["Deduct money; queue augmentation"]
    Queue --> Purchased["Emit AugmentationPurchased"]
    Purchased --> Install["InstallAugmentationsCommand"]
    Install --> HasQueue{"Queue non-empty?"}
    HasQueue -->|no| NoQueue["Rejected: no queued augmentations"]
    HasQueue -->|yes| Reset["RunReset.Prestige(state, setup)"]
    Reset --> Replace["Replace GameEngine state with reset state"]
    Replace --> ResetEvents["Emit prestige/reset events"]
    ResetEvents --> Result["Return AugmentationInstallResult"]
```

## 6. Cross-cutting progression and publication

The flows above update different parts of the aggregate rather than routing all progression through one generic economy or progression service:

- Player money is stored in `PlayerState`; server money is stored on each server state.
- Hacking level is derived from hacking skill experience. Hack and activity rewards feed skill experience through Core.
- Programs, hardware, augmentations, companies, factions, activities and Chronicle each have their own feature state within `GameState`.
- Unlocks are read from Chronicle state and can gate command availability or Core command handling. Hardware gameplay-unlock effects can grant unlocks.
- Gameplay events are accumulated by `GameEngine.Emit`; M5's commit boundary assigns sequence numbers, builds the immutable `GameView`, and publishes the view and events. Presentation formats those events into terminal notifications or updates its other views.

A successful command result and a published event are related but not interchangeable: the command result answers the caller's request; events communicate committed gameplay changes to observers. Rejected commands return a failure result without applying the requested mutation.

## Source references

### Presentation entry points
- [NetworkCommands.cs](../../NullByte.Presentation/Terminal/Commands/NetworkCommands.cs)
- [HackingCommands.cs](../../NullByte.Presentation/Terminal/Commands/HackingCommands.cs)
- [ProgramCommands.cs](../../NullByte.Presentation/Terminal/Commands/ProgramCommands.cs)
- [ActivityCommands.cs](../../NullByte.Presentation/Terminal/Commands/ActivityCommands.cs)
- [AugmentationCommands.cs](../../NullByte.Presentation/Terminal/Commands/AugmentationCommands.cs)
- [HardwareCommands.cs](../../NullByte.Presentation/Terminal/Commands/HardwareCommands.cs)
- [FactionCommands.cs](../../NullByte.Presentation/Terminal/Commands/FactionCommands.cs)
- [NarrativeCommands.cs](../../NullByte.Presentation/Terminal/Commands/NarrativeCommands.cs)

### Core handlers and state transitions
- [GameEngine.cs](../../NullByte.Core/Runtime/GameEngine.cs)
- [GameEngine.Network.cs](../../NullByte.Core/Runtime/GameEngine.Network.cs)
- [GameEngine.Operations.cs](../../NullByte.Core/Runtime/GameEngine.Operations.cs)
- [GameEngine.Programs.cs](../../NullByte.Core/Runtime/GameEngine.Programs.cs)
- [GameEngine.Activities.cs](../../NullByte.Core/Runtime/GameEngine.Activities.cs)
- [GameEngine.Companies.cs](../../NullByte.Core/Runtime/GameEngine.Companies.cs)
- [GameEngine.Factions.cs](../../NullByte.Core/Runtime/GameEngine.Factions.cs)
- [GameEngine.Hardware.cs](../../NullByte.Core/Runtime/GameEngine.Hardware.cs)
- [GameEngine.Augmentations.cs](../../NullByte.Core/Runtime/GameEngine.Augmentations.cs)
- [GameEngine.Chronicle.cs](../../NullByte.Core/Runtime/GameEngine.Chronicle.cs)
- [GameEngine.cs — commit and simulation](../../NullByte.Core/Runtime/GameEngine.cs)
- [OperationWaiter.cs](../../NullByte.Core/Gameplay/Operations/OperationWaiter.cs)
- [M5 — Main game loop](game-loop.md)
- [M7 — Script execution](script-execution.md)

## Review notes

- The diagrams describe terminal-driven entry points because they provide a clear, concrete route into the gameplay commands. Other Presentation surfaces may invoke the same Core contracts.
- Analyze is a timed operation, not a query.
- Backdoor access bypasses the adjacency check in `ConnectCommand`; it does not bypass the remote-connect unlock or discovery requirement.
- Current grow and weaken validation does not include the same hacking-level check as hack/backdoor.
- Only hacking faction work is currently accepted by Core.
- Hardware presentation effects are not applied in `GameEngine.Handle(PurchaseHardwareCommand)`; the handler grants gameplay unlocks only.
- Activity, operation and prestige completion details should be kept aligned with their Core resolvers as those systems evolve.

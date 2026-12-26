# Cloud Servers and Stable Server Identity

> **Historical:** Retained for design history only. This file is not an active specification; current behavior is documented in `Docs/`.

**Status:** Historical — implemented
**Owning projects:** `NullByte.Core`, `NullByte.Presentation`
**Scope:** Introduce a stable `ServerId` as the canonical server key across Core, content, persistence and views; reimplement the legacy cloud-server purchase, upgrade, rename and management feature on top of it; expose it through Core commands/queries, the Enhanced workspace page and the terminal `cloud` command.

## 1. Context and problem

Cloud servers existed in the legacy `v0.8.5` implementation as ordinary `Server` instances flagged `IsCloudServer`. Players purchased a server at a supported RAM tier, connected it to the home server and immediately discovered it; they could later upgrade its RAM or rename it by stable server ID while keeping connections, discovery, files and identity. A dedicated workspace page listed owned cloud servers, purchase costs and upgrade costs. The rewrite has not yet ported the feature.

The current rewrite keys every server reference by hostname:

- `NetworkState` dictionaries and connections,
- player home/current/discovered server strings,
- filesystem host keys and file/directory snapshots,
- active operation targets and event payloads,
- persistent `SnapshotServer`/`SnapshotPlayer`/`SnapshotFile` records and validation,
- content `GameSetup` definitions, links and initial files.

That works for a static authored network, but cloud servers are created at runtime and can be renamed. Renaming a hostname-keyed server would require coordinated updates across every collection, active operation and snapshot. The agreed direction is to make server identity a first-class, immutable `ServerId` and treat hostname as a mutable display/address label. Cloud servers then behave like every other server without hostname-migration rules.

## 2. Goals and non-goals

### Goals

- Make `ServerId` the canonical identity for all servers, connections, player location/discovery, files, active operations and snapshot references; hostname remains the player-facing mutable label.
- Reimplement legacy cloud-server purchase, RAM upgrade, rename and query behavior with the legacy balance defaults and rejection semantics.
- Persist cloud servers and stable IDs across save/load; remove cloud servers with run state on prestige.
- Expose the feature through the terminal `cloud` command in both shells and an always-available Enhanced workspace Cloud Servers page.
- Preserve existing hard invariants: all mutation runs on the game-owner loop through typed commands, queries are read-only, handlers are synchronous and validate before mutating, views/snapshots are immutable, events remain past-tense and rule matching stays event-payload-only.

### Non-goals

- Cloud scripting APIs, script RAM allocation or used-RAM accounting.
- Cloud-server deletion, refunds or resale.
- Cloud-specific network links beyond the automatic link to the home server.
- Network-map cloud markers, unlock/capability gating, or old-save/old-content migration.
- New project references, packages or changes to the fixed-step update pipeline.

## 3. User-visible behavior

### 3.1 Stable server identity and hostnames

- Every server has a stable `ServerId` that never changes.
- Authored servers receive explicit IDs in `Content/network.json`; purchased cloud servers receive a newly generated unique ID that is persisted in saves. IDs are opaque, non-empty, trimmed and unique within a game setup/network.
- Hostnames are unique case-insensitively after trimming. Renaming a cloud server changes only its hostname; its `ServerId`, connections, discovery, files, current-server status and active operations remain attached to the same server.
- Commands, queries and UI continue to display and accept hostnames where players interact; Core resolves hostnames to `ServerId` and carries IDs internally and in command targets.
- Existing event payloads keep hostname strings for readable notifications and off-thread rule templates. New cloud-server events carry both `ServerId` and `Hostname`.

### 3.2 Cloud-server creation

Purchasing a cloud server creates an ordinary rooted server with `IsCloudServer = true` and:

| Attribute | Value |
|---|---|
| Hostname | requested hostname, trimmed |
| RAM | requested supported tier |
| Starting/maximum money | `0` / `0` |
| Minimum/starting security | `1` / `1` |
| Base difficulty | `1` |
| Required hacking level | `1` |
| Growth parameter | `0` |
| Supported ports / required ports | empty / `0` |
| Root access | `true` |
| Backdoor | `false` |
| Files | empty filesystem |
| Connections | directly connected to the game's home server |
| Discovery | immediately in the player's discovered set |

Purchase does not emit `ServerConnected`, `ServersDiscovered` or `RootAccessGranted`; those events describe moving the player, scanning or nuking. It emits `CloudServerPurchased`.

### 3.3 Pricing and limits

Supported RAM tiers are `8, 16, 32, 64, 128, 256` GB. The legacy balance values are authored in `Content/balance.json`:

| Key | Default |
|---|---:|
| `cloudServerMaxCount` | `5` |
| `cloudServerBaseCost` | `100000` |
| `cloudServerCostGrowth` | `2` |
| `cloudServerRamUpgradeBaseCost` | `50000` |
| `cloudServerRamUpgradeCostGrowth` | `2` |

- Purchase base cost: `cloudServerBaseCost * cloudServerCostGrowth ^ existingCloudServerCount`.
- Purchase at a tier above `8 GB` adds every intermediate RAM upgrade cost from `8 GB` to the requested tier.
- Upgrade cost from tier index `i` to a higher tier sums `cloudServerRamUpgradeBaseCost * cloudServerRamUpgradeCostGrowth ^ index` for each step. Upgrades only move to the next supported tier.
- Costs are computed as finite non-negative values, converted to `decimal` at the command/query boundary; a non-finite or out-of-range cost rejects with `cloud-cost-out-of-range` and the query reports that cost as unavailable (`null`).
- At the configured maximum count, purchase is rejected (`cloud-limit-reached`) and per-tier purchase costs in the query are unavailable (`null`).

### 3.4 Purchase, upgrade and rename rules

Validation occurs before any mutation, in this order:

- **Purchase** (`hostname`, `ramGb`): non-blank hostname (`cloud-hostname-required`), supported RAM tier (`cloud-ram-unsupported`), hostname not used by any existing server (`cloud-hostname-duplicate`), cloud count below maximum (`cloud-limit-reached`), home server exists (`cloud-no-home-server`), cost convertible (`cloud-cost-out-of-range`), player can afford it (`insufficient-funds`). On success charge once, add the server, connect it to home, discover it and emit `CloudServerPurchased`.
- **Upgrade** (`ServerId`): existing cloud server (`cloud-server-not-found` for unknown or non-cloud IDs), not at `256 GB` (`cloud-ram-maxed`), cost convertible (`cloud-cost-out-of-range`), affordable (`insufficient-funds`). On success charge once, raise RAM to the next tier and emit `CloudServerUpgraded`. Identity, hostname, connections, discovery, files, money/security, ports, root/backdoor and current-server references are preserved.
- **Rename** (`ServerId`, `newHostname`): existing cloud server (`cloud-server-not-found` for unknown or non-cloud IDs), non-blank new hostname (`cloud-hostname-required`), no other server currently uses the trimmed hostname case-insensitively (`cloud-hostname-duplicate`). On success update only the hostname and emit `CloudServerRenamed`. Case-only changes of the same server's hostname are allowed. Files, discovery, connections, current-server status and active operations continue to reference the same `ServerId`; active operations complete against the renamed server.

### 3.5 Cloud-server query/view

`GetCloudServersQuery` returns an immutable `CloudServersView`:

- `ServerCount`, `MaximumCount`,
- supported `RamTiers`,
- per-tier current purchase costs (`null` at the limit or when unrepresentable),
- owned cloud servers sorted by hostname (ordinal, case-insensitive): `ServerId`, hostname, RAM tier, next tier (`null` at max) and next upgrade cost (`null` at max/unrepresentable).

The same immutable `CloudServersView` is published in `GameView` so the page updates after purchase/upgrade/rename, load replacement and prestige without polling; the query uses the same builder for terminal and on-demand reads. Non-cloud servers never appear in the cloud list.

### 3.6 Persistence and prestige

- Save snapshots bump from version `10` to `11`. Versions `1–10` remain unsupported and are rejected; no migration is added.
- Snapshots store each server's `ServerId`, hostname, cloud flag, RAM, money, security, open ports, root and backdoor state. Authored servers must match their setup definitions; cloud servers carry a supported RAM tier and the fixed cloud-server definition values.
- Player home/current/discovered references, files and directories reference `ServerId` instead of hostname.
- Restore reconstructs authored servers from the setup plus cloud servers from the snapshot, reconstructs the automatic connection of each cloud server to the setup's home server, and restores mutable server/file/player state. Restore emits no events.
- Validation rejects missing collections, duplicate IDs or hostnames, cloud/authored ID or hostname collisions, unsupported RAM tiers, cloud counts above the current configured maximum, invalid money/security/port/root/backdoor state, unknown player/file server references, and cloud records with invalid fixed values (for example non-zero money, not rooted, open ports with no supported ports).
- Cloud servers are run-scoped: prestige constructs a fresh run from the authored setup and drops all cloud servers, their files, connections and discovery entries. Permanent state is unaffected.

### 3.7 Terminal `cloud` command

Available from the start in both shells, with no unlock gate. It dispatches typed commands/queries as `Actor.Terminal` and resolves owned cloud hostnames to stable `ServerId` values via `GetCloudServersQuery` before sending ID-targeted commands.

```text
cloud
cloud buy <hostname> <ramGb>
cloud upgrade <hostname>
cloud rename <hostname> <newHostname>
```

- `cloud` lists count/limit, each supported tier's current purchase cost (or at-limit indication), and each owned cloud server's hostname, RAM tier and next upgrade cost/tier (or maxed indication), sorted as the query.
- `cloud buy` parses a supported RAM tier, sends `PurchaseCloudServerCommand`, and prints success with hostname, RAM and cost or the Core rejection message as a terminal error.
- `cloud upgrade` resolves one owned cloud hostname case-insensitively; unknown/non-cloud targets produce a terminal error with the `cloud-server-not-found` message. Success reports the new RAM tier and cost.
- `cloud rename` resolves the owned cloud hostname and sends `RenameCloudServerCommand`; success reports the new hostname, rejection follows Core validation.
- Tab completion offers `buy`, `upgrade`, `rename` for the first argument; RAM tier literals after `cloud buy <hostname>`; and owned cloud hostnames for `cloud upgrade` and `cloud rename` first arguments. Hostname text positions have no completion.
- Help lists the command with its usage line.

### 3.8 Enhanced workspace page

The Enhanced workspace gains an always-available **CLOUD** tab alongside Terminal, Journal and Botnet. Existing focused-activity blocking rules apply: while a focused activity blocks the workspace, tab switching remains disabled and the page is not reachable until unblocked; the page itself starts no activity.

The page matches the legacy management surface and binds through session-aware view/query projection:

- summary cards for cloud server count/limit, player money and selected-tier purchase cost;
- purchase form with hostname input, RAM tier selector and purchase action; purchase is enabled only when hostname is non-blank, below the count limit, the tier cost is available and the player can afford it;
- owned-server list sorted by hostname with hostname, RAM display, upgrade action and rename input/action; upgrade is enabled only when a next tier exists and is affordable; rename is enabled only when the draft is non-blank and differs from the current hostname;
- status line reporting command success or the Core rejection message;
- RAM tier selection falls back to the first supported tier if the queried tier list no longer contains the selection, and an unchanged tier list is not rebuilt in a way that clears the selection;
- rename drafts and item identity survive reorder/rename and refresh by `ServerId`; stale async query results are discarded; load/session replacement and prestige clear or replace the list and re-query;
- the page re-subscribes through the active session on load replacement so no stale runtime is retained.

## 4. Architecture and ownership

### 4.1 Stable identity contracts

- Add `ServerId` as an immutable opaque value type in `NullByte.Core.Gameplay.Network` (string-backed, non-empty; comparisons ordinal).
- `ServerDefinition`, `ServerState`, `NetworkLink`, `InitialFile` and `GameSetup` carry IDs: `ServerDefinition(Id, Hostname, ...)`, `GameSetup.HomeServerId`, links and seeded files reference IDs. `GameSetup.Validate` rejects duplicate IDs and hostnames, a missing home ID, and dangling link/file IDs.
- `NetworkState` is keyed by `ServerId`, keeps a case-insensitive hostname index for player input, and stores connections as `ServerId` sets. Rename updates only the hostname and index.
- `PlayerState` stores `HomeServerId`, `CurrentServerId` and discovered `ServerId`s; `CurrentDirectory` remains a path.
- `FileSystemState` keys per-server files/directories by `ServerId`; file/directory snapshots reference `ServerId`.
- `OperationsState` records operation targets as `ServerId`; completion/cancellation resolves the server's current hostname for event payloads and notifications.
- `NetworkView`/query/event payloads keep hostname strings for display and rule templates; no narrative rule depends on `ServerId`. Internal mutation and snapshots never use hostname as identity.

### 4.2 Content and loading

- `Content/manifest.json` format version bumps from `2` to `3`; `ContentLoader.CurrentFormatVersion` becomes `3` and rejects earlier versions.
- `Content/network.json` gains an explicit `id` for each server, replaces `homeHostname` with `homeServerId`, and uses server IDs in `connections[].from`/`to` and each file's `serverId` instead of hostname. Hostnames remain separate display fields.
- The starter network keeps its current hostnames as the authored IDs (`home`, `n00dles`, `kiosk-04`, `campus-wifi`, `foodnstuff`) and preserves existing behavior.
- `Content/balance.json` adds the five cloud-server balance keys; `BalanceConfig`, `ContentLoader` mapping and validation enforce non-negative integer max count, finite non-negative costs and cost growth at least `1`.

### 4.3 Cloud-server Core feature

Add a `NullByte.Core/Gameplay/CloudServers/` feature following existing Core concern/feature conventions:

- `CloudServerFormulas` owns tier list, pricing and next-tier logic driven by `BalanceConfig`.
- `CloudServerMessages.cs` defines:
  - `PurchaseCloudServerCommand(string Hostname, int RamGb)`,
  - `UpgradeCloudServerCommand(ServerId ServerId)`,
  - `RenameCloudServerCommand(ServerId ServerId, string NewHostname)`,
  - `GetCloudServersQuery`,
  - `CloudServerResult(ServerId ServerId, string Hostname, int RamGb, decimal Cost)`,
  - `CloudServersView`/`CloudServerView`,
  - events `CloudServerPurchased`, `CloudServerUpgraded`, `CloudServerRenamed`.
- `CloudServerHandlers.cs` validates and mutates through the feature's command/query context capabilities; `CloudServerFeatureRegistration.cs` registers commands, query; no update handler is needed because cloud servers have no per-step simulation work.
- `ServerState` gains `IsCloudServer` and carries the cloud flag; cloud creation uses the ordinary server state/definition rather than a parallel server runtime.
- `GameProjection` includes the cloud view built from the same immutable-data builder.
- Cloud servers are owned by network state (run-scoped), not a separate state module; prestige's fresh network already removes them.

### 4.4 Persistence

- `GameSnapshot.CurrentVersion` becomes `11`.
- `SnapshotServer` adds `ServerId`, `IsCloudServer` and `RamGb`; server capture/restore uses IDs. `SnapshotPlayer`, `SnapshotFile` and `SnapshotDirectory` replace hostname references with IDs.
- `GameSnapshot.Validate` first validates server records against setup definitions plus dynamic cloud definitions, builds a known-server context containing authored and cloud IDs, then validates player/files/network references against it.
- Snapshot validation remains strict and fails closed; no best-effort restore.

### 4.5 Presentation ownership

- Add `Terminal/Commands/CloudCommands.cs` and register it in `TerminalCommandCatalog`; it depends only on `IGame`/Core contracts and uses shared terminal formatting/error conventions.
- Add `CloudServersViewModel` (and item view model keyed by `ServerId`) under `Presentation/ViewModels`, `EnhancedCloudServersView` under `Presentation/Views`, and a CLOUD tab in `EnhancedWorkspaceView`/`EnhancedWorkspaceViewModel`; keep WPF concerns/theme resources in `Presentation`. View models query Core and submit typed commands; they never access mutable game state.
- The page uses view/session projection rather than retaining mutable state; no new dependency direction is introduced.

## 5. Dependencies and migration

- No new project dependencies: `Core` remains `System.Reactive`-only; `Presentation` references `Core` and `Scripting`; `ScriptApi` is unchanged.
- This is a breaking content-format and save-format change by design. `Content/manifest.json` version `3` packs are accepted; version `2` packs, old save versions `1–10`, and old hostname-keyed snapshots are rejected as unsupported.
- Existing authored content and tests migrate to explicit server IDs. The checked-in network/balance content is updated to the new shape.

## 6. Implementation phases

1. **Stable server identity foundation**
   - Add `ServerId`, update `GameSetup`/`ServerDefinition`/`NetworkState`/`PlayerState`/`FileSystemState`/`OperationsState` and event emission to carry IDs internally and hostnames in payloads.
   - Update content network shape/format version and loader; update snapshot shape/validation to version `11` and keyed references.
   - Update all existing Core/Presentation/Scripting tests and fixtures; verify existing gameplay, persistence and prestige behavior is otherwise unchanged.
2. **Cloud-server Core feature**
   - Add balance keys/formulas, messages, handlers, registration, server flag/creation, query/view and projection.
   - Update snapshot validation/restore for dynamic cloud servers; verify prestige, save/load and rejection behavior.
3. **Presentation surfaces**
   - Add terminal `cloud` command, completion and help.
   - Add Enhanced CLOUD tab/page with legacy-equivalent view-model behavior and session handling.
   - Add Core and Presentation tests, update docs.

## 7. Acceptance criteria

### Stable identity

- [ ] `ServerId` is immutable and used as the canonical key in `NetworkState`, connections, player references, files, active operations and snapshots; no internal state key for a server is its hostname.
- [ ] Renaming a cloud server changes only its hostname; `ServerId`, files, discovery, connections, player location, maintained state and active operations remain attached, and an active operation completes against the renamed hostname.
- [ ] Duplicate server IDs or hostnames, unknown home/link/file IDs and malformed IDs are rejected by setup/content validation.
- [ ] Existing hostname-facing behavior, events, rules, terminal commands/scripts and views remain correct after the identity migration.

### Cloud gameplay

- [ ] Purchase at every supported tier charges the legacy formula (including intermediate RAM upgrade costs), creates the specified ordinary rooted cloud server connected to home and discovered, and emits `CloudServerPurchased` only.
- [ ] Purchase rejects with the specified codes in the specified validation order for blank/duplicate hostnames, unsupported tiers, count limit, missing home, out-of-range cost and insufficient funds, leaving state and money unchanged.
- [ ] Upgrade moves only to the next tier, charges the legacy formula once, preserves identity and all other state, rejects maxed/non-cloud/unknown/out-of-range/unaffordable cases without mutation, and emits `CloudServerUpgraded`.
- [ ] Rename preserves identity, connections, discovery, files, current-server status and active operations, allows case-only self-renames, rejects blank/duplicate/non-cloud/unknown cases without mutation, and emits `CloudServerRenamed`.
- [ ] `GetCloudServersQuery` and the published cloud view return only cloud servers sorted by hostname with count/limit, supported tiers, tier purchase costs (unavailable at limit/unrepresentable) and next-tier upgrade costs (unavailable at max).

### Persistence and lifecycle

- [ ] Snapshot version is `11`; versions `1–10` are rejected as unsupported.
- [ ] Save/load round-trips authored and cloud servers by `ServerId`, hostnames, cloud flags, RAM, mutable server state, connections, discovery, player location and files; restore emits no events.
- [ ] Snapshot validation rejects the malformed cases listed in §3.6, including cloud/authored collisions and unknown references.
- [ ] Prestige removes cloud servers and their run-scoped state while preserving permanent state; a loaded runtime behaves identically to a fresh/prestige runtime for authored servers.

### Presentation

- [ ] Terminal `cloud` lists the catalog and supports `buy`, `upgrade` and `rename` with Core validation messages, completion and help, without an unlock gate, in both shells.
- [ ] Enhanced workspace exposes an always-available CLOUD tab; actions obey count/limit, affordability, max-tier and draft-change rules; RAM selection and rename drafts behave as specified across refresh/reorder; stale async results and session replacement are handled safely.
- [ ] All owning docs and checked-in content are updated to the implemented format/behavior.

## 8. Verification and documentation

Run from the repository root in PowerShell:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet test NullByte.slnx
dotnet format NullByte.slnx --verify-no-changes --severity warn
```

Run `dotnet test NullByte.Core.Tests` first, then Presentation/Scripting tests, then the full solution.

Required test coverage:

- **Core:** identity setup validation; network/player/files/operations behavior under rename and restore; cloud formulas (tier pricing, intermediate costs, growth, invalid configuration); purchase/upgrade/rename success and every rejection case with no partial mutation; query ordering/cost availability/view publication; event emission; snapshot version `11` round-trip and malformed validation; prestige removal of cloud servers.
- **Presentation tests:** terminal `cloud` listing/commands/rejections/help/completion/hostname resolution/session replacement; Enhanced page view-model affordability, disabled states, tier selection, rename-draft identity preservation across reorder, refresh after commands, stale async results, load/session replacement and prestige; content loader format version `3` mapping and rejection of version `2`/legacy network fields.
- **Existing suites:** update fixtures/content for `ServerId`; retain existing gameplay/narrative/activity/persistence assertions; add coverage that rules continue receiving hostname payloads and scripts remain unchanged.

Update living docs with implemented behavior:

- `Docs/ARCHITECTURE.md`: stable `ServerId` ownership/canonical references, content format `3`, snapshot version `11`, cloud feature contracts/views, operations/rename behavior.
- `Docs/GAMEPLAY.md`: implemented cloud-server slice, pricing/creation rules, terminal/page behavior, persistence and prestige.
- `Docs/WPF.md`: Enhanced CLOUD tab and terminal `cloud` command/completion behavior.
- `Content/network.json`, `Content/balance.json`, `Content/manifest.json`: migrated network IDs/format version and cloud balance keys.

Do not launch the WPF app for visual inspection without explicit approval.

## 9. Open questions and risks

No blocking open questions remain; the agreed direction is stable canonical `ServerId`, Core + Enhanced page + terminal `cloud` command, legacy cloud behavior and always-available access.

Risks:

- **Broad identity migration:** hostname is used across many Core and test paths; changing reference types to `ServerId` and reviewing every hostname-keyed collection is required to avoid missed references. The identity phase lands with the full existing suite green before cloud feature work starts.
- **Rename with in-flight work:** active operations, scripts waiting on operations, files, current location and discovery must follow `ServerId`. Tests specifically cover rename during an active operation and while the player is on the cloud server.
- **Snapshot validation ordering:** cloud snapshot entries must be validated into the known-server context before player/file reference validation; malformed snapshots must fail without constructing a usable runtime.
- **Content/save breakage:** format `3` and snapshot `11` intentionally reject old content and saves; existing local fixtures/tests must be migrated, and no compatibility shims are added.
- **UI identity drift:** refresh/list reconciliation and command resolution must use `ServerId` rather than list index or stale hostname so rename/reorder and interleaved UI/terminal commands stay correct.

# M9 — Cloud server flow

**Status:** Draft for review — implementation gap recorded  
**Branch:** `feature/visual-architecture-documentation`

## 1. Scope and implementation status

Cloud servers were part of the previous game implementation, but they are **not implemented in the current rewrite**. This document therefore separates:

1. The legacy behavior verified in tag `v0.8.5`.
2. The current rewrite's ordinary server/network model.
3. The previously agreed direction for bringing cloud servers back.

It does not present the legacy command handlers as if they were current rewrite behavior. Under the documentation convention, M9 cannot be marked complete until the feature exists in the current implementation and its new flow can be traced through current Core, Presentation and persistence code.

## 2. Current rewrite: ordinary server model

The current rewrite builds its network from `GameSetup.Servers` and `GameSetup.Connections`. Each `ServerDefinition` becomes a `ServerState`; each configured link is inserted in both directions. `ServerState` already contains the ordinary server data used by gameplay: hostname, money, security, difficulty, hacking requirement, growth, RAM, supported/open ports, root access, backdoor and connections.

There is currently no cloud-server flag on `ServerDefinition` or `ServerState`, no cloud-server purchase/upgrade/rename commands, no cloud-server query/view, and no dynamic network-add operation exposed through the current network command contracts. The supplied `Content/network.json` is a static network definition.

```mermaid
flowchart TD
    Setup["GameSetup: Servers + Connections"] --> Network["NetworkState constructor"]
    Network --> Definitions["Create ServerState for each ServerDefinition"]
    Network --> Links["Apply each NetworkLink in both directions"]
    Definitions --> State["GameState.Network"]
    Links --> State
    State --> Gameplay["Existing scan, connect, hack, grow, weaken, backdoor and analyze flows"]
    State --> Snapshot["NetworkState.Capture / Restore"]
```

This is the current implemented path. It is the natural integration point for cloud servers if they remain ordinary servers: cloud ownership would be an additional server attribute, not a second network or a parallel server runtime.

## 3. Agreed direction for the rewrite

The design decisions established so far are:

- A cloud server is a **normal server** with a cloud-server flag.
- It participates in the ordinary network and uses **normal connections**.
- Its purchase is paid from the **player's money**; cloud servers do not introduce a separate wallet or economy owner.
- Its behavior should preserve the relevant behavior from the old version.
- Avoid naming the cloud-server concept “rules”, because that term already has another meaning in the game.

These are design constraints, not claims about current implementation. The exact current command surface, configuration names, limits, cost formulas and lifecycle still need to be implemented and verified against the legacy behavior.

## 4. Legacy purchase flow (v0.8.5)

In the legacy implementation, `PurchaseCloudServerCommandHandler` validates the hostname, supported RAM tier, hostname uniqueness, maximum cloud-server count and existence of a home server. It calculates the purchase cost, subtracts money from the player, creates an ordinary `Server` with `isCloudServer: true`, connects it to the home server, discovers it for the player and publishes a `CloudServerPurchasedFact`.

```mermaid
flowchart TD
    Player["Player chooses hostname and RAM tier"] --> Command["PurchaseCloudServerCommand"]
    Command --> Validate["Validate hostname, tier, uniqueness, limit and home server"]
    Validate -->|invalid| Reject["Rejected result; no server added"]
    Validate -->|valid| Cost["Calculate purchase cost"]
    Cost --> Funds{"Can player pay?"}
    Funds -->|no| Reject
    Funds -->|yes| Deduct["Subtract cost from player money"]
    Deduct --> Create["Create ordinary Server with IsCloudServer = true"]
    Create --> Connect["Connect server to home server"]
    Connect --> Discover["Add server to player's discovered set"]
    Discover --> Fact["Publish CloudServerPurchasedFact"]
    Fact --> Result["Return CloudServerResult"]
```

The legacy purchase test verifies that the new server is rooted, has zero money capacity, starts at minimum security, has no backdoor, is connected to home and is immediately discovered. It also verifies that the player pays the cost.

The legacy RAM tiers are 8, 16, 32, 64, 128 and 256 GB. Buying above the base tier includes the intermediate upgrade costs. The maximum number of cloud servers and cost growth are balance-configured.

## 5. Legacy lifecycle beyond purchase

The old implementation also supported:

- **Upgrade:** find the server by stable ID, verify that it is a cloud server, determine the next supported RAM tier, charge the player and increase that server's RAM. The server identity and network links remain intact.
- **Rename:** find the server by stable ID, verify that it is a cloud server, validate hostname uniqueness and rename the existing server. Identity, discovery and connections remain intact.
- **List/query:** return only cloud servers, sorted by hostname, along with count/limit, supported purchase tiers, purchase costs, next RAM tier and next upgrade cost.

These operations are not present in the current rewrite. The legacy tests cover purchase validation, tier pricing, maximum count, upgrade/rename identity preservation and query projections.

## 6. Current rewrite integration points

When the feature is implemented, the expected path should reuse the existing network and server model:

```mermaid
flowchart TD
    UI["Presentation cloud-server surface"] --> Contract["Typed Core command/query contracts"]
    Contract --> Runtime["IGame / GameRuntime dispatch"]
    Runtime --> Engine["GameEngine handler"]
    Engine --> Player["PlayerState: subtract purchase/upgrade cost"]
    Engine --> Network["NetworkState: add or update ordinary ServerState"]
    Network --> Graph["Ordinary Connections graph"]
    Network --> Discovery["PlayerState discovered-server set"]
    Engine --> Event["Cloud-server gameplay event(s)"]
    Engine --> View["Immutable network/cloud-server view"]
    Event --> Publish["GameRuntime commit and publish"]
    View --> Publish
    Publish --> UI
```

This diagram is an integration outline, not an implemented flow. It intentionally keeps cloud-server ownership and presentation separate from server simulation: once created, a cloud server should be handled by the same network, hacking, port, operation and connection code as any other server, with cloud-specific behavior limited to the operations that require the flag.

## 7. Persistence implications

The current snapshot captures server gameplay state by hostname and restores it against the server definitions supplied by `GameSetup`. It does not currently capture a dynamically created server definition or a cloud-server flag. Consequently, merely adding a runtime-only server to `NetworkState` would not make it survive save/load.

A complete implementation must decide and test how dynamically purchased servers are represented durably. At minimum, save/load must preserve:

- Cloud-server identity/flag and stable identity if commands address servers by ID.
- Hostname and RAM tier.
- Network connection to home (and any later supported links).
- Discovery state.
- Any mutable ordinary server state that is expected to survive, subject to the existing snapshot policy.

Validation must reject malformed or duplicate cloud-server records and ensure that restored connections reference known servers. This is a required implementation concern, not current behavior.

## 8. Source references

### Current rewrite
- [GameSetup.cs](../../NullByte.Core/Gameplay/GameSetup.cs) — static server and network-link definitions.
- [ServerState.cs](../../NullByte.Core/Gameplay/Network/ServerState.cs) — ordinary mutable server state.
- [NetworkState.cs](../../NullByte.Core/Gameplay/Network/NetworkState.cs) — server creation, connection graph, snapshot capture and restore.
- [GameEngine.Network.cs](../../NullByte.Core/Runtime/GameEngine.Network.cs) — scan, connect, network queries and server interactions.
- [NetworkMessages.cs](../../NullByte.Core/Gameplay/Network/NetworkMessages.cs) — current network command/query/event contracts.
- [network.json](../../Content/network.json) — current static starter network.
- [NetworkGameplayTests.cs](../../NullByte.Core.Tests/NetworkGameplayTests.cs) and [NetworkServerModelTests.cs](../../NullByte.Core.Tests/NetworkServerModelTests.cs) — current network/server behavior and snapshot tests.

### Legacy reference (tag v0.8.5)
- [CloudServerCommands.cs](https://github.com/lycilph/NullByte/blob/v0.8.5/NullByte.Core/Gameplay/CloudServers/CloudServerCommands.cs)
- [PurchaseCloudServerCommandHandler.cs](https://github.com/lycilph/NullByte/blob/v0.8.5/NullByte.Core/Gameplay/CloudServers/PurchaseCloudServerCommandHandler.cs)
- [UpgradeCloudServerCommandHandler.cs](https://github.com/lycilph/NullByte/blob/v0.8.5/NullByte.Core/Gameplay/CloudServers/UpgradeCloudServerCommandHandler.cs)
- [RenameCloudServerCommandHandler.cs](https://github.com/lycilph/NullByte/blob/v0.8.5/NullByte.Core/Gameplay/CloudServers/RenameCloudServerCommandHandler.cs)
- [GetCloudServersQuery.cs](https://github.com/lycilph/NullByte/blob/v0.8.5/NullByte.Core/GameRuntime/Queries/GetCloudServersQuery.cs)
- [CloudServerCommandTests.cs](https://github.com/lycilph/NullByte/blob/v0.8.5/NullByte.Core.Tests/GameRuntime/CloudServerCommandTests.cs)
- [CloudServerFormulas.cs](https://github.com/lycilph/NullByte/blob/v0.8.5/NullByte.Domain/Gameplay/CloudServerFormulas.cs)

## Review notes

- The current rewrite has no cloud-server implementation; M9 records this gap rather than inventing current behavior.
- Cloud servers should remain ordinary network servers with an explicit cloud-server flag, not a separate network or server runtime.
- The player pays for cloud servers. No cloud-specific money balance is introduced.
- The legacy implementation provides concrete purchase, upgrade, rename and query behavior to compare against when the rewrite feature is implemented.
- Persistence is a major difference from the legacy runtime flow: dynamic server creation must be represented in the current snapshot/restore model before cloud servers can be considered complete.

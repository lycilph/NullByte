# Hardware Upgrades

**Status:** Proposed — superseded for implementation by `Specs/HARDWARE_UPGRADES_AND_ENHANCED_INTERFACE.md`  
**Scope:** General hardware-upgrade system and its first upgrade, a premium cyberdeck.

## Context

NullByte currently has a classic interface. Hardware upgrades will provide a general progression and customization system in which the player can purchase hardware that changes or expands the game. The system must accommodate upgrades with different effects and different prestige-reset behaviour.

The first hardware upgrade is a premium, cyberpunk-inspired cyberdeck. One of its effects is to unlock a faithful recreation of the interface from NullByte v0.8.5. The cyberdeck may also unlock additional gameplay progression, independently of its interface effect.

Each hardware upgrade has its own standalone identity. Hardware does not belong to a shared fictional manufacturer or product line.

## Goals

- Establish an extensible system for purchasable hardware upgrades.
- Support both permanent and run-scoped ownership.
- Allow an upgrade to provide multiple independent effects.
- Integrate gameplay unlocks with the existing progression mechanisms.
- Make the legacy v0.8.5 interface an unlockable presentation option, without tying interface selection to gameplay state.
- Preserve hardware ownership and interface selection across save/load as appropriate.

## Non-goals

- Defining a complete catalogue of future hardware.
- Establishing a shared manufacturer, brand, or product-line structure.
- Changing the current classic interface as the default.
- Making interface selection affect gameplay balance or progression.
- Recreating unrelated v0.8.5 functionality that no longer applies to the current game.

## Hardware upgrade model

Each hardware upgrade should have, at minimum:

- A stable unique identifier.
- Its own name, description, and standalone identity.
- A purchase price and availability requirements.
- An ownership scope: **permanent** or **run-scoped**.
- One or more effects.

The model must not assume that an upgrade has only one effect or that all effects are of the same kind. Effects should be represented through an extensible mechanism rather than special-case behaviour tied to individual upgrade IDs.

The initial effect categories include:

- **Presentation unlocks**, such as making an alternative interface available.
- **Progression unlocks**, such as making additional game content or progression paths available.
- Other gameplay or capability effects as future upgrades require them.

The system should use the existing progression and rule mechanisms where applicable. It must not introduce a parallel progression-unlock framework.

## Ownership, purchasing, and prestige

- Hardware is purchased using the game's existing economy.
- Purchase validation must check availability, prerequisites, and affordability before changing state.
- A failed purchase must not partially modify currency, ownership, or effects.
- Ownership scope is defined per upgrade.
- Permanent ownership survives prestige and is retained across runs.
- Run-scoped ownership is cleared by prestige according to the existing run-reset lifecycle.
- The system must support upgrades of both scopes at the same time.
- Effects are derived or applied in a consistent way from current ownership. Loading a save, recalculating effects, or starting a run must not apply an effect more than once.
- Save/load must preserve permanent ownership and current run-scoped ownership.

The first cyberdeck defined by this specification is **permanent** and must survive prestige.

## Effects and progression integration

An upgrade may provide several effects simultaneously. Effects must remain independent: for example, unlocking an interface must not implicitly unlock gameplay content, and a gameplay unlock must not depend on the player selecting a particular interface.

Gameplay progression effects must integrate with the existing progression state and unlock mechanisms. Availability and effects should be queryable through immutable game-facing views, following the existing Core ownership and query conventions.

Presentation-only effects must not introduce WPF or other presentation dependencies into Core. Core should expose the relevant unlock state; Presentation is responsible for making the corresponding presentation option available.

## First upgrade: premium cyberdeck

The first hardware upgrade is a top-of-the-line cyberdeck with a distinctive cyberpunk-inspired identity and name. Its name should identify the hardware itself, not the legacy interface it unlocks. Its exact name is intentionally left open for content/design work.

The cyberdeck has the following requirements:

1. It is purchasable through the hardware-upgrade system.
2. It has permanent ownership and survives prestige.
3. It unlocks the legacy v0.8.5 interface as an available presentation option.
4. It may independently unlock additional gameplay progression. Such progression is a separate effect and must not be coupled to interface selection.
5. The legacy interface recreation should be visually faithful to v0.8.5. Deviations are acceptable where required by changed game functionality, the current architecture, or usability.

The specific price, purchase prerequisites, and any additional progression unlocks are content decisions to be defined before implementation of the cyberdeck's balance and content.

## Interface selection

- The existing classic interface remains the default.
- The legacy interface is unavailable until the player owns the cyberdeck.
- Purchasing the cyberdeck unlocks the legacy interface option; switching interfaces is free.
- The player can switch between the classic and legacy interfaces at any time after unlocking the legacy option.
- The selected interface is a presentation preference, not gameplay state. It must not affect game simulation, progression, or balance.
- The selected interface persists across save/load and application restarts.
- If a save or configuration references the legacy interface but the corresponding unlock is not owned (for example, due to invalid or migrated data), the game must fall back safely to the classic interface.

## Architecture and ownership

- **Core** owns hardware definitions, ownership state, purchase validation and transactions, and gameplay effects.
- **Core** exposes immutable query/view data for available upgrades, owned upgrades, purchase eligibility, and relevant unlock state.
- **Presentation** displays the hardware-upgrade catalogue and purchase state, provides purchase interactions through the established command flow, and applies presentation-specific effects such as interface availability and rendering.
- **Persistence** stores hardware ownership at the appropriate scope and stores the selected interface preference.
- Core must remain independent of WPF and presentation implementation details.
- The implementation should follow existing game-loop command ownership, immutable view/query, progression, and persistence conventions.

## Implementation phases

### H1 — Hardware model and ownership

- Define hardware upgrade metadata and ownership scopes.
- Add persistent and run-scoped ownership state.
- Integrate ownership with save/load and prestige reset behaviour.
- Add purchase validation and atomic purchase handling.
- Expose the catalogue and ownership through immutable views.

### H2 — Extensible effects and progression integration

- Define an extensible effect representation that supports multiple effects per upgrade.
- Integrate gameplay unlock effects with existing progression mechanisms.
- Expose presentation unlock state without introducing presentation dependencies into Core.
- Ensure effects are deterministic and cannot be duplicated by recalculation or loading.

### H3 — First cyberdeck content

- Define the first premium cyberdeck as a permanent hardware upgrade.
- Set its name, description, price, and purchase requirements.
- Configure its legacy-interface unlock effect.
- Define and configure any independent progression unlock effect before implementing that content.

### H4 — Legacy interface and selection

- Recreate the v0.8.5 interface with the fidelity described above.
- Keep the current classic interface as the default.
- Unlock the legacy option through cyberdeck ownership.
- Add free interface switching and persist the selected preference.
- Handle invalid or unavailable saved selections safely.

### H5 — Verification and documentation

- Add automated tests for ownership scopes, purchases, prestige, persistence, and effect evaluation.
- Verify that multiple effects can coexist and are not applied more than once.
- Verify that Core has no presentation-framework dependency.
- Perform a visual comparison of the legacy interface against v0.8.5.
- Update gameplay and relevant architecture documentation.

## Acceptance criteria

- Hardware upgrades can be defined without adding upgrade-specific branches to the general purchase and ownership flow.
- An upgrade can have multiple independent effects.
- Both permanent and run-scoped ownership are supported.
- Permanent ownership survives prestige; run-scoped ownership is reset by prestige.
- Purchase failures leave currency, ownership, and effects unchanged.
- Ownership and effects restore correctly after save/load without duplication.
- Gameplay unlock effects use the existing progression mechanisms.
- The first cyberdeck is permanent and unlocks the legacy interface option.
- The classic interface remains available and is the default.
- Switching between unlocked interfaces is free and does not change gameplay state.
- Interface selection persists across save/load and restarts.
- The legacy interface is visually faithful to v0.8.5, subject to the stated exceptions.
- Core remains independent of WPF and other presentation implementation details.

## Open content decisions

- The cyberdeck's final name, description, price, and purchase prerequisites.
- Whether the first cyberdeck has an additional progression unlock, and what that unlock contains.
- The detailed catalogue and balance of future hardware upgrades.

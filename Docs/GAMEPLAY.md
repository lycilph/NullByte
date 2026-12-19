# NullByte Gameplay, Progression and Narrative

**Status:** Agreed target model. Stage 1 implements only the headless command/query/event foundation; the systems below land in later rewrite stages. The full rationale and signatures are in `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md` section 8.

## State split

Mutable progression state is divided into permanent and run-scoped containers:

| `PermanentState` (survives prestige) | `RunState` (replaced on prestige) |
|---|---|
| Installed augmentations and install count | Player money, skills and current server |
| Faction favor | Network, servers and filesystem (except carried home files) |
| Purchased program IDs | Botnet and current activity |
| Home-server files and directories | Employment and company reputation |
| Permanent rule completions and unlocks | Faction invitations, membership and reputation |
| Permanent narrative entries, seen flags and discoveries | Run rule completions and unlocks |
| Completed dialogue entries and recorded choices | Queued augmentations, pending scenes and run narrative entries |
| | Random state and progression mode |

Prestige is an in-place command on the loop: install queued augmentations, increment the install count, convert faction reputation to favor via the balance formula, and replace `RunState` with a fresh run constructed from catalogs and the initial network. Only permanent data and carried home files survive.

## Unlocks

- Unlocks are flat string IDs declared as C# constants.
- `IsUnlocked(id)` checks the permanent and run unlock sets; there are no capability catalogs, unlock conditions, systems or milestones.
- Fresh runs grant initial unlocks. Freeplay pre-grants every unlock at run creation, so gameplay checks do not branch on mode.
- Unlock display metadata and journal/guide entries live in JSON; the guide derives from the current unlocked set.

## Unified rules

Progression and narrative share one C# rule list:

```csharp
public enum ProgressionScope { Run, Permanent }

public sealed record ProgressionRule(
    string Id,
    ProgressionScope Scope,
    Func<GameEvent, bool> Matches,      // event payload only; safe off-thread
    Func<GameState, bool>? CanApply,    // optional loop-thread check
    ImmutableArray<RuleEffect> Effects);
```

Effects are a small closed set: `GrantUnlock`, `LogEntry`, `QueueDialogueScene`, `RecordDiscovery`, `EvaluateFactionInvitations`.

Flow:

1. The loop applies a transition and publishes events.
2. An Rx subscriber evaluates `Matches` on each event without touching mutable state.
3. For matching rules it submits `ApplyRuleCommand(ruleId, triggeringEvent)` with `Actor.System`.
4. On a later iteration the loop checks completion for the rule's scope and `CanApply`, renders templates from event/state, and applies all effects as one command.

Content IDs referenced by rules live in JSON; triggers, effects and state predicates stay in C#.

## Narrative log and dialogue

- Messages and discoveries append immutable entries to one log with a scope and `Seen` flag. `MarkNarrativeSeenCommand` sets seen. No delivery queue, synthesized delivery IDs or acknowledgement sets.
- Discoveries are recorded into permanent state by rule effects when file-derived events match.
- Dialogue is authored JSON trees (entries, nodes, replies) with no conditions, additions or requirement fields. Rule effects queue scenes; commands record choices, advancement and completion. Completed entries/choices are permanent; queued scenes are run-scoped.

## Systems

| System | Model |
|---|---|
| Skills | Accumulated XP; pure level/XP formulas plus augmentation modifiers in `SkillRules`; emit a level-gain event when derived level changes. |
| Activities | JSON courses, training, facilities, companies/careers/ranks, crimes and faction work mapped directly to Core records. Current activity and employment are run state; fixed steps award XP, money and reputation; promotion is a pure check of skills/reputation; crimes use run random state. |
| Factions | JSON definitions with flat typed requirements, enemies and work kinds. Invitations run on the loop via `FactionRules` through a rule effect. Reputation is run-scoped; favor permanent; joining checks enemies. |
| Augmentations and prestige | JSON catalog with typed effect multipliers, prerequisites, sellers, price/reputation, repeatability. `PurchaseAugmentationCommand` queues; `InstallAugmentationsCommand` performs prestige. Modifiers are pure derived values; offer views are queries. |

## Content

JSON files under `Content/` with a manifest are loaded and validated by a Presentation adapter into immutable Core catalogs. JSON holds unlock/guide metadata, narrative log entries/templates, discoveries, dialogue trees and gameplay definitions (activities, factions, augmentations, balance, network, programs). No old-content compatibility is required.

## Removed concepts

Generic `GameCondition` trees, fact payload filters, capability/system/milestone catalogs, `IFactsProcessor` pipelines, narrative delivery queues/acknowledgement sets, dialogue condition fields, the hardcoded journal guide and the save/session-swapping prestige flow.

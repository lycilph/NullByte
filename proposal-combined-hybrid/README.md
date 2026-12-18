# Combined Hybrid — NullByte Content Editor mockup

One linked, self-contained HTML mockup (opens offline by `file://`, no CDN/fonts/images, no build)
of the hybrid in `CONTENT_EDITOR_SPECIFICATION.md`: **B (Catalog Workbench) is the foundation,
A (Graph Atlas) is an editable view over the same working copy, C (Guided Studio) supplies the
two wizards.** Decisions honoured throughout: separate author exe, never the in-game script
editor (§3 D1); drafts in memory, Publish writes source `Content/*.json` (§3 D2, §10); wizards
only for *add server + connection* and *add narrative event*, **no milestone wizard** (§3 D3);
v1 slice = `network`/`progression`/`narrative/*` with the graph fully editable (§3 D4).

This folder is a mockup only. It modifies no code, docs, spec or other proposal folders.

## Page inventory

| Page | Job | Spec |
|---|---|---|
| `index.html` | Combined concept: annotated shell, how B+A+C compose, what was taken from each proposal and why, tradeoffs, spec mapping, navigation to every page | §1, §3 D5, §13 |
| `workspace.html` | **Hero.** Catalog rail (network/progression/narrative), searchable/facet-filterable/sortable tables with row badges + draft markers, row→detail (server tuning + ports cross-check; milestone fact/filters/grants + condition builder; event message), Problems/JSON/Output drawer. Search, facets, draft chip, row selection, column sort, placeholder fix, self-gating demo all live. | §6, §10, §11 |
| `graph.html` | Editable Atlas view of the *same* workspace: Network/Progression/Narrative/All layers, clickable nodes → inspector (details/relationships/JSON), Focus mode, Wire mode with edge-kind confirmation, drop-and-create, legend type toggles, pan/zoom, minimap, red seeded-fault overlay | §7 |
| `wizard-server.html` | Add server + connection: clone/manual/template start, hostname uniqueness, tuning (money/difficulty/level/growth/RAM), ports + `requiredPorts ≤ ports` cross-check, wiring, live network-placement + analyze-style preview, review/impact, staging | §8.1, §8.3 |
| `wizard-event.html` | Add narrative event: template, fact picker with payload fields, `filters[]`, message with placeholder checking, **live terminal/journal preview as you type**, one-click `{host}` fix, review checklist that fails/passes with the text | §8.2, §8.3 |
| `overview.html` | Whole-content overview: per-file health for the v1 slice plus read-only activities/balance/factions/augmentations entries, §11 coverage table, counts | §2, §9, §11, §13.1 |
| `publish.html` | Drafts/Publish: dirty files, impact, interactive validation gate (Publish disabled with stated reason until the error is fixed and warnings acknowledged), per-file diff tabs vs source, §9 source-resolution note, mock atomic publish | §9, §10, §13 |
| `styles.css` / `app.js` | Shared theme (dark primary; Light toggle), shell/tables/forms/drawer, graph primitives, wizard steps/previews; helpers, theme, drawer, tabs, toast, Ctrl+K palette | §5.3 |

Shared top nav on every page: Concept · Workspace · Graph · Server wizard · Event wizard ·
Overview · Publish (draft count). All links are relative and resolve inside this folder
(minus external `<a>` only where they point to sibling mockup pages).

## The consistent worked example (NEW draft content, marked NEW/draft everywhere)

Real surrounding data was inspected from `Content/manifest.json` (`nullbyte.default` v1.0.0),
`Content/network.json` (50 servers, 68 connections), `Content/progression.json`
(39 capabilities, 0 systems, 15 milestones, 7 programs), `Content/narrative/events.json`
(13 events), plus discoveries/dialogue/images counts (3 / 10 / 1). New items invented for the
mockup and carried identically across all pages:

- **Server** `tidelane-exchange` (`network.json`, cloned from `harbor`): maxMoney 625,000
  (between harbor 425,000 and ledgerline 1,150,000), difficulty 13, requiredHackingLevel 26,
  RAM 16, ports `[http, sql, ssh]` (**http included**), `requiredPorts 2 ≤ 3` ✓, wired
  `harbor → tidelane-exchange` (reachable from `home`).
- **Capability** `market.inspect` ("Inspect market", `progression.json`) — granted only by the
  new milestone, and **authored-only until Core wires a verb** (§8.3 warning, not an error).
- **Milestone** `expansion.market.first-tidelane-hack` (`progression.json`): fact
  `server.hack-completed`, filters `succeeded = true` **and** `targetHostname = tidelane-exchange`,
  grants `[market.inspect]`. Created/edited via Workspace detail + condition builder and the
  graph inspector — **there is deliberately no milestone wizard** (§3 D3, §2 non-goals).
- **Event** `system.tidelane-first-hack` (`narrative/events.json`, act-1/network, scope `run`):
  same fact + filters, message using `{targetHostname}` / `{moneyTransferred}`.

### Seeded fault (one primary fault, spec §11 / §13.3)

The draft event message also contains **`{host}`**, which is not a payload field of
`server.hack-completed` (payload: `succeeded`, `targetHostname`, `hostname`,
`moneyTransferred` — as used by the real `system.first-external-action`). Editor-only code
`NB5xxx` (placeholder range per §11). It surfaces coherently, from the one validation result:

- `workspace.html`: Events row ✗ badge, event-detail field error, Problems drawer error row,
  header `Publish ✗1`;
- `graph.html`: red event node with `! NB5xxx` badge and red `{host} ✗` edge from the fact;
- `wizard-event.html`: preview prints literal red `{host}` in terminal **and** journal;
  Step-4 checklist FAILs; "Apply fix" button (`{host} → {targetHostname}`);
- `publish.html`: `events.json` blocked, Publish button disabled with the reason named;
- `overview.html`: §11 coverage table FAIL row.

Fixing the token in any one place (Workspace event message, wizard Step 2, or the wizard's fix
button) clears it everywhere in that page's live session — the §13.3 acceptance story. The
Publish page simulates the same clearing with a clearly-labelled mock checkbox.

## Key flows

1. **Add the server via wizard** (`wizard-server.html`, §8.1/§13.2): clone harbor → tune to the
   worked-example values → confirm `requiredPorts 2 ≤ 3` with http present → wire to `harbor` →
   review → stage. The preview map/analyze summary update on every keystroke.
2. **Add the same server via graph** (`graph.html`, §7.2/§13.2): click `harbor`, Wire mode,
   click `tidelane-exchange` (or drop-and-create a server, then wire it), confirm the inferred
   `connected-to` kind in the inspector. The confirm panel shows the exact
   `connections[]` write. Result must be the identical diff as flow 1 — §13.2 is a test, and
   both pages stage into the same `network.json` draft model.
3. **Fix the placeholder blocking publish** (§13.3): edit `{host}` → `{targetHostname}` in
   `wizard-event.html` Step 2 (or Workspace event detail). Badge, drawer, graph overlay,
   preview and (after warning acknowledgements) the Publish gate all clear; `events.json`
   becomes publishable while the other two files were publishable throughout (§10 per-file gate).
4. **Self-gating milestone** (§11 Error, §13.4): on `workspace.html`, select the NEW milestone
   and *Add condition* → `CapabilityAvailable market.inspect` (the capability only this
   milestone grants). The detail validation, a Problems-drawer error row and the graph story
   (`graph.html` inspector note/relationships) all flag NB5xxx simultaneously; removing the
   row clears it. The seeded primary fault remains `{host}` — self-gating is shown as a
   reproducible check, not a second planted fault.
5. **Publish** (`publish.html`, §10): tick the mock `{host}` fix and both warning
   acknowledgements (unwired `market.inspect`; five shipped `grants []` milestones) → Publish
   enables with no blockers stated → mock publish narrates per-file atomic writes of only the
   3 dirty files. With any blocker unticked the button stays disabled and its `title`/reason
   line names exactly what is missing.

## Mapping to spec sections / phases (§12)

- **Foundation B (§6, Phase 1–2):** `workspace.html` — catalogs, tables, detail forms
  (fact/filter/grants pickers, condition builder over typed leaves
  `CapabilityAvailable`/`ProgramOwned`/`MilestoneCompleted`/`DiscoveryRead`/
  `DialogueEntryCompleted`/`DialogueChoiceRecorded`), referenced-by, Problems drawer,
  clone path. Dialogue/discoveries/images are catalog-depth only in v1 (§3 D4).
- **Graph A (§7, Phase 4):** `graph.html` — layers, labeled/colored edges
  (`connected-to`/`grants`/`requires`/`triggered-by`/`references`), Focus/backlinks,
  wire-with-confirmation, drop-and-create. Facts are dashed read-only anchors.
- **Wizards C (§8, Phase 3):** the two wizard pages only. Server wizard ends with staging,
  never a local write; event wizard's preview is labelled approximate (§8.2).
- **Store/source/publish (§5.1, §9, §10, Phase 1–2):** header source chip + `publish.html`
  resolution order, `bin/` refusal, manifest re-check, per-file atomic writes, no-op
  byte-stability; header dirty count and gate reasons are consistent on every page.
- **Coverage (§11, Phase 2):** `overview.html` table plus live badges; severities follow
  §11 (self-gating and placeholder = Error; unreachable/never-granted/grants-[] = Warning;
  listener-less facts and orphans = Info; anchors `home`/facts exempt).
- **Architecture (§5.2, Phase 1):** the concept page states the separate-exe boundary —
  `NullByte.ContentEditor` may reference `NullByte.Content` + `NullByte.Infrastructure`
  only, never Domain/Core/Presentation/Scripting/ScriptApi. No existing rule is weakened.

## Tradeoffs of the combination (also on `index.html`)

Bought: one validation result drives field errors, badges, graph overlays, Problems and the
Publish gate; the presentation fits the question (compare rows / see topology / guided
creation) without losing the draft. Paid: three VM surfaces over one model; graph
hit-testing + layout stability is the highest-risk phase (§12 Phase 4 spike); wire-mode
confirmation is deliberate friction against silent-wrong-JSON; two server-creation paths
must stay diff-identical (§13.2 test obligation); wizard previews stay labelled-approximate
until a shared renderer exists (§12 open questions).

## Mock-vs-real gaps (explicitly not implemented here)

- **Real validators:** placeholder/coverage checks are simulated in JS against the real ids,
  payload fields and §11 severities. The real tool reuses `NullByte.Content` validators plus
  `FactPayloadFilterValidator` and editor coverage checks through the Infrastructure store
  (§5.1); NB codes here are placeholders (§11).
- **Atomic publish:** `publish.html` narrates temp-file + replace per dirty file and the
  no-op guarantee; no file is ever written by this mockup.
- **Layout sidecar:** graph positions here are hand-placed in-page. Real positions persist
  keyed by `(layer, type, id)` outside `Content/` (§7.3; default
  `%LocalAppData%/NullByte/ContentEditor/graph-layout/<contentId>.json`, still an open
  question, §14.1).
- **Source resolution:** the resolved root is displayed, not discovered — real walk-up,
  `bin/` refusal, saved-path and manifest re-check (§9) are described, not executed.
- **Session continuity:** pages share data by *convention* (identical ids/text), not by a
  runtime store — fix `{host}` on the wizard and the graph page (separately loaded) still
  shows it red until you fix it there too. In the real exe all three are VMs over one
  working copy, so the clearing is simultaneous (§3 D5, §13.3).
- **Editing depth:** server/milestone/event details are live for the excerpt rows; other
  catalogs (connections, programs, discoveries, dialogue, images) are detail excerpts.
  Dialogue-tree canvas editing is out of the v1 slice (§3 D4) by design.
- **Theme:** Light is a CSS-variable toggle (cheap, per B); real verification is Phase 5.

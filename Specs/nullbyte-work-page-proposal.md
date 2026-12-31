# Work page proposal: CorpNet

> **Historical:** Retained for design history only. This file is not an active specification; current behavior is documented in `Docs/`.

**Status:** Historical — implemented
**Baseline:** `master` at `df6652a9` ("Implement Enhanced activity pages: Study, Training and Crime (#421)")
**Related:** `Specs/nullbyte-activity-pages-spec.md`, `Specs/ENHANCED_REMAINING_PAGES.md` §3, §5.2
**Mockup:** `mockups/work-page.html` (interactive: company, career, Not employed / Employed / On shift, Focused / Background)

## 1. Goal

Add the Enhanced **Work** page for company employment, built with the same frame, lifecycle and rules as the implemented Study, Training and Crime pages, but with its own fictional service and visual identity.

There is no Enhanced Work page today; company work is reachable only through terminal commands and the focused/background activity panel. This proposal supersedes `ENHANCED_REMAINING_PAGES.md` §5.2 for Work, in the same way `nullbyte-activity-pages-spec.md` supersedes that draft for the other three activity pages. In particular, the Work page uses the existing smaller `ActivityPageViewModel` base and direct `ShowWorkCommand`, **not** the generic navigation/catalog framework in that draft.

| Page | Fiction | Question it answers | Centrepiece |
|---|---|---|---|
| Work | **CorpNet**, the corporate career network | Who employs me, what does this job pay, and what is my next promotion? | **Employee badge + promotion ladder** |

**Out of scope:** balance or command changes, save format, terminal commands, Classic shell, Factions, other remaining pages, new image assets, and the old generic page framework.

## 2. Concept and distinct visual identity

**CorpNet** is the city's licensed-employment portal: a plain, bureaucratic intranet that treats people as personnel records. Its page is an **employee badge clipped over a payroll ledger and promotion ladder**.

- **Badge (centrepiece header):** a warm laminate ID card in the middle of the dark interface. It carries a computed company monogram, the company name and description, the employment stamp (`NOT EMPLOYED`, `EMPLOYED` or `ON SHIFT`), the current role and company reputation. A slot, perforated edge and barcode ornament make it read as a physical badge. This is deliberately unlike Study's terminal stream, Training's biometric scan and Crime's dark dossier.
- **Promotion ladder (centrepiece body):** a vertical numbered rail of every rank in the selected career. Passed ranks, the current rank, the next rank and the entry rank are marked in words; the current rank expands into the next promotion's requirement bars. It answers "what is next?" directly from catalog requirements and player skill levels.
- **Payroll ledger:** a compact ruled panel with salary/s, reputation/s, XP/s and reputation weights for the current rank (or the offer preview when not employed), captioned **Focused estimates**.
- **Shift ledger:** while clocked in at the selected company, a Warning-accented strip shows the actual elapsed time and accumulated money, reputation and XP from `ActivityView` (not estimates), similar to Crime's actual earned value.
- **Tone:** Consolas throughout, tabular numbers, uppercase tracked labels, payroll/HR vocabulary (`Clock in`, `Clock out`, `Offer preview`, `On shift`).

### Proposed theme brushes

Add to `Interfaces/Enhanced/Resources/EnhancedTheme.xaml`; all views use `DynamicResource`.

| Brush | Colour | Use |
|---|---|---|
| `WorkAccentBrush` | `#D9B65C` (brass) | CorpNet wordmark, section kickers, promotion-ladder next/entry markers, monogram lettering on the dark monogram tile |
| `WorkBadgeBrush` | `#EAE3D0` (warm badge stock) | Badge surface and inverted text on the employed stamp |
| `WorkBadgeInkBrush` | `#16221B` (dark ink) | Primary text, borders, monogram tile and barcode details on the badge |
| `WorkBadgeMutedBrush` | `#4F5E54` (muted ink) | Secondary text and decorative rules on the badge |

Semantic colours do not change: actions and progress use `AccentBrush`; the running badge stamp, shift ledger accent and clocked-in action use `WarningBrush`; state is always also written in text.

## 3. Decisions to approve

| # | Question | Recommendation | Alternative |
|---|---|---|---|
| D1 | Catalog `CompanyRankQueryResult` exposes raw `SalaryPerSecond`, raw `ReputationPerSecond` and no reputation weights, so the page cannot show accurate Focused-mode pay or explain reputation. | Extend the query result with calculated Focused salary/s, calculated Focused reputation/s and raw reputation weights (the same kind of small, read-only Core addition as D2 in the activity-pages spec). Keep the existing raw fields unchanged for the terminal. | Presentation-only: show raw catalog values and label them loosely, or omit reputation/s and weights. Figures would disagree with actual Focused rewards and augments. |
| D2 | Distinct identity should not leak into semantic colours or hard-coded hex values. | Add the four Work brushes in §2 to `EnhancedTheme.xaml`. | Use only existing theme brushes (identity from layout only). |
| D3 | Core's `StartCompanyWorkCommand(companyId, careerId)` accepts a different career even while employed, but the existing employment model is "apply to a career when not employed; work the current career when employed". | Follow the existing model: when employed at a company, the other career remains browsable for its ladder but the action is disabled with `Already employed in <Career>`. | Allow switching careers through the page; this needs an explicit product decision because it changes jobs without a separate confirmation. |
| D4 | Companies have a supported `Description` field, but all three entries in `Content/activities.json` are empty. | Add one-sentence descriptions in content (sample copy in the mockup); hide the line if empty. | Leave empty and remove the description line from the badge. |
| D5 | Live Work rates could use a bigger delta tracker for money, reputation and every skill. | Show actual **accumulated** money/reputation/XP for the selected running shift from `ActivityView`, and keep all catalog figures labelled Focused estimates. No new live rate is displayed. | Generalise `ActivityRateTracker` for all values; more code than the page needs. |
| D6 | Action wording should feel like the subject without hiding the Core meaning. | Use `Apply for <Career>`, `Clock in` (submits `StartCompanyWorkCommand(..., ActivityMode.Focused)`) and `Clock out` (shared `ActivityPresenter.StopCommand`). | `Start work` / `Stop work`. |

## 4. Page layout

The page uses the shared `ActivityPageFrame` at the real 1200 × 800 minimum: 190 px page sidebar and roughly 470 px of content width. Nothing clips or scrolls horizontally; the content column scrolls vertically.

### 4.1 Shell and navigation

- Add `Work` to `EnhancedPage` immediately before `Study` in the Progression rail order; rail icon `Building2`.
- Visible when the effective `GameView.Unlocks.Unlocked` contains `UnlockIds.ActivitiesWork` (`activities.work`). Unlock loss, in-place prestige, runtime replacement and fallback follow the existing shell/`ActivityPageViewModel` rules; `NavigateTo` and `CanShow` remain the single gate.
- Add `WorkPageViewModel Work`, `IsWorkPage`, `IsWorkVisible`, `ShowWorkCommand` and `PageFor(ActivityTarget.CompanyWork) => EnhancedPage.Work`. D1 blocking therefore allows Workspace and the Work page while company work is focused, and starting from Work keeps the player on Work with the live display.
- `IsRunningOnThisPage` is true for any `ActivityTarget.CompanyWork`; the existing `ActivityModeSwitch` occupies the frame actions slot while it runs. Stopping hides the switch while keeping the page open.

### 4.2 Sidebar (190 px)

- Brand: `CorpNet` in `WorkAccentBrush`, subtitle `Corporate career network`.
- Company list in catalog order (the content order is also the progression order), using `VenueButtonStyle`:
  - name;
  - detail line in words: `Not employed`, `Employed · <Rank>` or `On shift · <Rank>`.
- Selection is preserved by company ID; clicking another company changes only the selected company.

### 4.3 Badge header

- Paper card (`WorkBadgeBrush`, `WorkBadgeInkBrush`) with 62 px monogram tile on the left: two-letter monogram computed from the company name (initials of words, or first two letters for a single word), brass lettering on the ink tile and a barcode ornament.
- Right side: company name uppercase, status stamp, optional content description, role line and `Company reputation <value>`.
- Status stamp precedence:
  1. `ON SHIFT` — the running target is `CompanyWork` at this company and the selected career is the running career (`WarningBrush` fill, dark foreground);
  2. `EMPLOYED` — the company has an active job (`WorkBadgeInkBrush` fill, badge-stock text);
  3. `NOT EMPLOYED` — otherwise (outline ink).
- Role line: `<Career> · <Rank>` when employed; otherwise `No current position`.
- The badge exposes one accessibility summary, e.g. `Pixelworks, employed, Software, Junior Developer, company reputation 140`.

### 4.4 Career selector

- A two-button segmented tab row for the company's careers (Software, Security).
- Selection is preserved by career ID. On activation precedence is: running `CompanyWork` target's company and career, then previously selected IDs if present, then first company/career in catalog order. A running target that arrives before the catalog loads is stored as pending selection.
- When employed at the company in another career, the selected tab still renders that career's ladder and offer ledger, but the action is disabled and the status line says `You already work at <Company> in <Career>.`

### 4.5 Compensation ledger

- Dark `ActivityPanelStyle` panel with kicker `COMPENSATION · FOCUSED ESTIMATES`, or `OFFER PREVIEW · <ENTRY RANK> · FOCUSED ESTIMATES` when not employed.
- Rows (label left, value right):
  - `Salary` — `$<value>/s`;
  - `Reputation` — `+<value>/s`;
  - `Skill XP` — `Hacking +0.4 XP/s, Charisma +0.1 XP/s` (ordered by `SkillIds.All`);
  - small footer `Reputation weights: Hacking 85% · Charisma 15%` from `ReputationWeights` (share of total weight).
- Values come from the new Focused fields (D1) or `ExperiencePerSecond`; missing/zero values show `—` where appropriate. When not employed, the preview uses the highest rank the player qualifies for at that company's current reputation (the Core entry-rank rule).
- When employed in another career or when no entry rank is qualified, the panel shows the selected career's first rank preview with a clear caption or `—` instead of implying an active package. Unqualified Apply is disabled with a text reason; Core remains the final validator and its rejection message is always shown.

### 4.6 Shift ledger (only while the selected company and career are the running target)

- Warning-accented panel above the compensation ledger:
  - heading `● ON SHIFT · <elapsed>` and the current mode word (`FOCUSED` / `BACKGROUND`);
  - actual `Earned $<MoneyEarned:N2>`, `Reputation +<CompanyReputationGained:0.##>`;
  - actual XP gains from `ExperienceGained`.
- All values come from the active `ActivityView`; nothing is optimistic. When another activity runs, the panel is hidden and the status line names what is running.

### 4.7 Promotion ladder (centrepiece)

- Dark panel with brass kicker `PROMOTION LADDER · FOCUSED ESTIMATES`.
- One row per rank in the selected career, in content order: numbered node on a vertical rail, rank name, right-aligned salary/s, rank status chip and requirement text (`RequirementsText` from Core; `No additional requirements` when empty). While employed in the selected career, the current rank's requirement line is omitted and the next rank's requirements are carried by the expanded promotion block below it so they are not repeated.
- Status chips, first match wins:
  - `PASSED` — rank below the current rank;
  - `CURRENT` — current rank of the employed career;
  - `NEXT` — immediately above the current rank;
  - `ENTRY` — when not employed, the highest rank the player would enter at (Core's stop-at-first-unmet qualification rule);
  - `UPCOMING` — other ranks.
- Inside/after the `CURRENT` row, a `NEXT · <RANK>` block shows one progress row per requirement of the next rank:
  - company reputation `current / required` with bar and `met` or `needs N`;
  - each required skill in `SkillIds.All` order with player level `current / required`, bar and `met` or `needs N`;
  - bars use `AccentBrush`; the text carries the state, never colour alone.
- If all requirements are met: `Requirements met — clock in to promote.` At the top rank: `Top of the ladder — no further promotion.`
- All salary figures inside the ladder are covered by the panel's `FOCUSED ESTIMATES` kicker.

### 4.8 Action button

Full-width button below the ladder, styled like `CrimeActionButtonStyle` (accent normally, Warning fill while running, dimmed disabled):

| State | Label | Enabled | Command |
|---|---|---|---|
| Not employed, entry rank qualified, no other activity | `Apply for <Career>` | Yes | `ApplyForCompanyCommand(companyId, careerId)` as `Actor.Ui` |
| Not employed, no qualified entry rank | `Apply for <Career>` | No; text reason in status | — |
| Employed in selected career, no other activity | `Clock in` | Yes | `StartCompanyWorkCommand(companyId, careerId, ActivityMode.Focused)` |
| Running this company/career/rank | `Clock out` | Yes | `ActivityPresenter.StopCommand` |
| Employed in another career | `Already employed` | No | — |
| Another activity running, or page/shared presenter busy | Current label | No | — |

A successful Apply reloads the catalog and keeps the page on the company, now showing the employed badge and `Clock in` (two-step apply, then work). Rejection/exception text from Core is written to the status line unchanged.

### 4.9 Status line

The shared frame footer uses page status when present, otherwise the shared `ActivityPresenter.Status`, exactly like the other pages. Context text (when idle) is concise:

- not employed: `<Company> · <Career>: apply as <Entry Rank> (Focused offer preview).`
- employed: `<Rank> in <Career> at <Company>. Next: <Next Rank>.` or `Top rank reached.`
- running selected: `On shift at <Company> as <Rank>. Actual rewards are in the shift ledger.`
- other activity: `Another activity is running: <ActivityDisplay.Label>.`
- other career while employed: `You already work at <Company> in <Career>.`

## 5. Behaviour and data flow

- **Commands:** Apply and Clock in go through the base `StartAsync` helper (`Actor.Ui`), so busy/status/reload/exception handling matches Study/Training/Crime. Clock out and mode changes use the shared presenter commands.
- **Catalog load:** `GetActivityCatalogQuery`; rows are reconciled in place by company ID, career ID and rank ID, never cleared/rebuild on refresh.
- **Refresh triggers:** the base already reloads on activation, action success, `ActivityStarted`, `ActivityStopped`, `SkillLevelGained`, `PrestigeCompleted`, effective-unlock changes and runtime replacement. Work additionally reloads on `CompanyHired` and `CompanyPromoted` through a small `ActivityPageViewModel` virtual event hook (the base's `HandleEvent` remains private; other pages ignore the hook). Insufficient-funds stop text from the base remains visible; company work itself has no tuition cost.
- **Live view:** `ApplyView` stores `GameView.Activity` and player skills; shift ledger and entry/next calculations update from the immutable view. No timer is added; elapsed/live values update when views are delivered.
- **Runtime replacement:** clear catalog, pending company/career IDs, live activity and computed promotion rows; rebuild from the new runtime. **Prestige (same runtime):** invalidate in-flight loads, keep company/career selections that still exist and reload.
- **No WPF types in the view model.** Core remains the single source of employment, rank, promotion and formula rules.

## 6. Core query extension (D1)

`NullByte.Core/Gameplay/Companies/CompanyQueryResults.cs`:

```csharp
public sealed record CompanyRankQueryResult(
    string Id,
    string Name,
    string CareerId,
    decimal SalaryPerSecond,
    double ReputationPerSecond,
    ImmutableDictionary<string, double> ExperiencePerSecond,
    ImmutableDictionary<string, int> RequiredSkills,
    double RequiredCompanyReputation,
    string RequirementsText,
    bool IsCurrent,
    double FocusedSalaryPerSecond,
    double FocusedReputationPerSecond,
    ImmutableDictionary<string, double> ReputationWeights);
```

In `ActivityHandlers.Handle(GetActivityCatalogQuery …)`, populate the new fields using the existing formulas — no new rule code:

- `FocusedSalaryPerSecond`: `ActivityFormulas.CalculateJobSalaryPerSecond(rank, context.Balance, modifiers)`;
- `FocusedReputationPerSecond`: `ActivityFormulas.CalculateJobReputationPerSecond(rank, company, context.Balance, modifiers, context.GetSkillLevel)`;
- `ReputationWeights`: `rank.ReputationWeights` (raw dictionary, as D2 did for `SuccessWeights`).

Existing raw `SalaryPerSecond`/`ReputationPerSecond`/`ExperiencePerSecond` stay unchanged so terminal output and existing tests are not redefined. Fix any other constructors the compiler reports and add one Core test pinning every company/career/rank's calculated values and weights against content and `balance.json`.

## 7. Architecture and files

```text
NullByte.Core/
├── Gameplay/Companies/CompanyQueryResults.cs        D1 fields
└── Gameplay/Activities/ActivityHandlers.cs          populate D1 fields

NullByte.Presentation/Interfaces/Enhanced/
├── ViewModels/Activities/
│   ├── WorkPageViewModel.cs                         page state, commands, reconciliation
│   ├── WorkCompanyViewModel.cs                      sidebar company row
│   ├── WorkCareerViewModel.cs                       career tab
│   ├── WorkRankViewModel.cs                         ladder row + expanded next-promotion block
│   ├── PromotionRequirementViewModel.cs             requirement bar row
│   └── WorkAdvisor.cs                               pure entry-rank/promotion/format helpers
├── Views/Activities/
│   └── WorkPageView.xaml(.cs)
├── ViewModels/EnhancedShellViewModel.cs             Work page, gating, D1 PageFor, disposal
├── Views/EnhancedShellView.xaml                     rail tab + page host
└── Resources/
    ├── ActivityPageStyles.xaml                      badge, ledger, ladder, tab, action styles
    └── EnhancedTheme.xaml                           four Work brushes

Content/activities.json                                optional company descriptions (D4)
Docs/WPF.md                                           Work page section
NullByte.Core.Tests/                                 Core query extension test
NullByte.Presentation.Tests/
├── ViewModels/Activities/WorkPageViewModelTests.cs
├── ViewModels/Activities/WorkAdvisorTests.cs
├── ViewModels/ActivityPagesShellTests.cs            Work shell gating/D1 cases
└── Views/WorkPageViewTests.cs
```

`ActivityPageViewModel` gets one small virtual hook for the two company events; no generic framework is revived. `ActivityPresenter`, `ActivityDisplay`, persistence and terminal formatting stay as they are.

## 8. Accessibility and responsive rules

- Company rows, career tabs and the action button are keyboard-focusable buttons with visible focus treatment and `AutomationProperties.Name` text.
- Badge summary, stamp and role are text; `ON SHIFT`/`EMPLOYED`/`NOT EMPLOYED` are never colour-only. Each ladder row exposes rank name, status, salary and requirements in its automation name; `NEXT` requirement rows expose `current / required` and `met`/`needs` in text.
- No new animation; existing reduced-motion rules are unaffected.
- At 1200 × 800: the badge wraps text inside its card, the ledger wraps the skill line, ladder requirement lines wrap, and the content scrolls vertically only. No horizontal scrollbar or clipping; add a view layout assertion test like Training/Crime.

## 9. Tests

| Area | Cases |
|---|---|
| Core (D1) | Focused salary/s and reputation/s match formulas and content for every rank; reputation weights match content; raw fields and terminal output unchanged |
| WorkAdvisor | Entry rank follows Core stop-at-first-unmet rule (including zero reputation and no qualified rank); promotion requirement ordering and progress clamp; top rank; monogram derivation; rate/weight formatting |
| Work page view model | Selection precedence running > previous > first for company, career and pending catalog; Apply/Clock in/Clock out command arguments and Focused mode; disabled states for other activity, busy, other career, unqualified apply; Core rejection/exception status; Focused estimate labels; live shift actual money/reputation/XP only for matching target; reload on `CompanyHired`/`CompanyPromoted`; in-place row reconciliation; runtime replacement clearing pending/live state; prestige keeping valid selections; shared stop/background/status and busy race protection |
| Shell | Work rail visibility from `activities.work` including unlock loss/in-place prestige; `PageFor(CompanyWork)` D1 allows Workspace and Work only; starting from Work stays on Work; target change while blocking; deactivate/activate/dispose; rail fits at 800 px |
| View | 1200 × 800 no horizontal clipping; automation names for badge/ladder/skill requirements; keyboard focus on company/career/action; no hex colours in `WorkPageView.xaml` |

## 10. Acceptance criteria

- [ ] Work rail entry appears/disappears with effective `activities.work`; Work sits before Study; fallback and D1 blocking match the other activity pages.
- [ ] CorpNet page uses the shared frame, `ActivityPageViewModel` lifecycle and `ActivityModeSwitch`; starting from Work keeps the page and live display visible; Stop/Background stay in sync with Workspace and terminal.
- [ ] Sidebar companies and detail reflect employment/on-shift state from the catalog and live target; selection persists by ID and follows the stated precedence.
- [ ] Badge shows monogram, description (when authored), status stamp, role, company reputation and is clearly distinct from the other three pages using only `DynamicResource` brushes.
- [ ] Career tabs switch ladders; when employed in another career, the action is disabled with a text explanation.
- [ ] Compensation ledger shows Focused-labelled salary/s, reputation/s, XP/s and reputation weight shares from the D1 query fields; live shift shows actual accumulated rewards from the view.
- [ ] Promotion ladder shows all ranks with PASSED/CURRENT/NEXT/ENTRY/UPCOMING text states, requirement progress toward the next rank and top-rank handling; no colour-only states.
- [ ] Apply/Clock in/Clock out submit the correct commands, disable while busy or another activity runs, and surface Core status text unchanged; no optimistic mutation.
- [ ] No stale state, duplicate subscriptions or in-flight result applied after deactivate, runtime replacement or prestige.
- [ ] Usable by keyboard at 1200 × 800 with automation names and no horizontal clipping.
- [ ] Core D1 test and presentation tests cover the cases in §9; `dotnet build`, `dotnet test` and `dotnet format --verify-no-changes --severity warn` pass; `Docs/WPF.md` updated.

## 11. Suggested implementation slices

1. **S1 — Core and helpers:** D1 query fields, Core test, `WorkAdvisor` and its tests.
2. **S2 — Page and shell:** `WorkPageViewModel`/row view models, base event hook, shell `Work` page/gating/rail, tests.
3. **S3 — View and finish:** `WorkPageView`, badge/ledger/ladder styles, theme brushes, view/accessibility tests, content descriptions, `Docs/WPF.md`, full verification.

---

*Mockup company descriptions and player/company numbers are sample copy/values for review only; names, costs, rewards, durations, requirements and XP rates come from `Content/activities.json`. The only Core change proposed is the read-only query extension in D1.*

# Enhanced Dark Web page: Program broker

**Status:** Implemented — verified (T1–T5 complete)
**Baseline:** `master` at `0ad030bd` ("Implement Enhanced Network Map page (#433)")
**Owning areas:** `NullByte.Presentation` (page), `NullByte.Core` + `Content` (program listing metadata)
**Related:** `Specs/ENHANCED_REMAINING_PAGES.md` §3.1, §5.1, AC-06; `Specs/nullbyte-work-page-proposal.md` (page conventions); `Docs/WPF.md`
**Mockup:** `mockups/darkweb-page-broker-list.html` (Option B — Broker list; interactive)

## 1. Context and problem

The Enhanced interface has no Dark Web page. Programs are only listed and purchased through the terminal `programs` and `buy` commands; players cannot browse the catalog, see artwork, compare prices or buy in the shell. `Specs/ENHANCED_REMAINING_PAGES.md` reserves a Dark Web page backed by `GetProgramCatalogQuery` and `PurchaseProgramCommand`, with the generic catalog framework described in that draft.

This specification supersedes `ENHANCED_REMAINING_PAGES.md` §5.1 and AC-06 as they apply to Dark Web. It implements the approved **Option B — Broker list** mockup instead of the draft's generic card/list-detail page, with a small thematic image and a short theme line for every program. Program tagline and category are authored in content and exposed by Core (D1, D2). Like the implemented Work, Factions and Augmentations pages, the page builds on the existing `EnhancedQueryPageViewModel` and `ActivityPageFrame`, not the superseded generic framework.

| Page | Fiction | Question it answers | Centrepiece |
|---|---|---|---|
| Dark Web | **DARKWEB**, an unlicensed tool exchange | Which programs can I buy, what do they do, and can I afford them? | **Broker listing**: a filter sidebar and direct-action program rows with artwork, theme text, price and buy state |

**Out of scope:** gameplay balance, rules, prices, effects, ownership or purchase validation changes, save format, settings, terminal commands or terminal output changes, the Classic shell, other Enhanced pages, a detail/inspector pane, shopping cart or checkout, refunds or selling programs, search, user-configurable sorting, new program definitions, compatibility fallbacks for old content or builds, and changing how `host.controls` gates purchases.

## 2. Concept and visual identity

**DARKWEB** is a terse, unlicensed exchange: a dark broker index that treats programs as listings with a themed thumbnail, a short sales line and a one-click price. It shares the existing Enhanced three-column shell and right Overview panel, but its page frame and listing rows use a muted rose accent to distinguish it from the green main UI, CorpNet's brass, Backchannel's lavender and the activity pages.

- **Sidebar (190 px):** `DARKWEB` wordmark, subtitle `Unlicensed exchange`, a `LISTINGS` filter group, a wallet box with live balance and owned count, and the trust caption `Seller verified · no refunds`.
- **Main:** shared frame title `Program broker`, a small uppercase caption row (`LIVE LISTINGS · PRICE ASCENDING` on the left, `PERMANENT UNLOCKS · BOUND TO THIS ACCOUNT` on the right), then the vertically scrollable listing.
- **Listing row:** a 56 px square program image, name, category tag, optional `OWNED` tag, short theme line, Core effect description, price and the Buy action. A thin left accent stripe using the page accent marks each row; artwork supplies the per-program colour rather than per-row hard-coded colours.
- **Tone:** Consolas for names, tags, prices and buttons; plain UI font for the short theme line and effect description. All state is written in words as well as colour.

### Theme brushes

Add to `Interfaces/Enhanced/Resources/EnhancedTheme.xaml`; all views use `DynamicResource`.

| Brush | Colour | Use |
|---|---|---|
| `DarkWebAccentBrush` | `#FF7A8A` (rose) | DARKWEB wordmark, caption kicker, active filter border/accent, row left stripe |
| `DarkWebAccentSurfaceBrush` | `#241A1F` (muted rose surface) | Active filter background and row hover tint |

Semantic colours do not change: affordable actions and owned emphasis use `AccentBrush`; unaffordable price and button use `DangerBrush`; text uses `PrimaryTextBrush` / `SecondaryTextBrush`; borders use `PanelBorderBrush`. No page or style hard-codes colours.

## 3. Approved decisions

| # | Decision | Consequences |
|---|---|---|
| D1 | **Add `tagline` to content directly.** Every program in `Content/programs.json` has a required `tagline`; Core `ProgramDefinition` and `ProgramOfferQueryResult` expose it. No Presentation-owned metadata file and no fallback. | Core/content/loader/query contract changes; content validation rejects missing or blank taglines; terminal `programs` output stays unchanged. |
| D2 | **Add `category` to content directly.** `ProgramCategory { Network, PortOpener, Root, Utility }` is required on every program and exposed through the query. Sidebar filters use the category; no inference from effects. | Core/content/loader/query contract changes; future programs choose a category explicitly; all current seven programs are categorised in `Content/programs.json`. |
| D3 | **No fallback; use PNG kept in `Content/images`.** Seven 256×256 PNG thumbnails live in `Content/images/programs/<program-id>.png` and are linked into Presentation resources. No default/generic artwork or deleted/blank-catalog fallback metadata. | Content tests require one PNG per checked-in program; view lookup maps program ID directly to its resource. A custom content pack with a missing image is a content defect and leaves the image area empty rather than substituting art. |
| D4 | **Reuse `ActivityPageFrame`.** Page-local styles live in `DarkWebPageStyles.xaml`; title is `Program broker`; `Price ↑` sits in the footer actions slot; the right Overview panel stays unchanged. | 190 px shared sidebar narrows the content column to roughly 470 px at 1200×800; layout tests and ellipsis + tooltip cover it. |
| D5 | **Re-evaluate affordability in place.** Live `GameView.Player.Money` and `host.controls` update existing row view-model properties and bound controls; rows and Buy buttons are never recreated on view ticks. `GetProgramCatalogQuery` runs only on lifecycle/refresh triggers. | Affordability, labels, tooltips, price colour and button enabled state change through property notifications on the same row instances; no collection reset/replace and no per-tick query. Core remains the final validator. |
| D6 | **Presentation-only filter state.** Active filter survives page switches; it resets to All offers on runtime replacement and is never saved. In-place prestige keeps the active filter. | Filter is not persisted in settings or saves and is not tied to catalog identity. |

## 4. Page layout and behaviour

### 4.1 Shell and navigation

- Add `EnhancedPage.DarkWeb`. The rail entry sits after **Network Map** and before **Botnet**, labelled `Dark Web`, with a Lucide mask icon (`VenetianMask`, matching the mockup).
- Dark Web is **always visible** (the existing `IsPageUnlocked` default is `true`), regardless of unlocks or programs owned. It has no visibility binding.
- Add `DarkWebPageViewModel DarkWeb`, `IsDarkWebPage`, `ShowDarkWebAsync`, `CanShowDarkWeb`, and the centre-page `Grid` hosting `DarkWebPageView DataContext="{Binding DarkWeb}"`. Wire `NotifyNavigationCommands`, `NavigateTo` deactivation, `ActivateCurrentPageAsync` (so returning from System or Network Map re-activates Dark Web), and `Dispose`.
- `CanShow` follows the existing focused-activity blocking rule: Dark Web is not an activity target, so while `ActivityPresenter.IsBlocking` is true the rail entry is disabled; if blocking starts while Dark Web is selected, the shell returns to Workspace. There is no `PageFor` mapping for Dark Web.
- Dark Web is a normal three-column centre page; the right Overview panel, rail, session footer and shell shortcuts are unchanged. The rail already scrolls vertically; confirm the added entry fits at 1200×800.

### 4.2 Sidebar (`ActivityPageFrame.Sidebar`, 190 px)

- Brand `DARKWEB` in `DarkWebAccentBrush`, subtitle `Unlicensed exchange` styled as secondary text.
- Section label `LISTINGS` in uppercase secondary text.
- Five filter buttons in this order with right-aligned counts: `All offers`, `Network`, `Port openers`, `Root`, `Owned`. Each is a full-width keyboard-focusable button styled like `VenueButtonStyle`; the active filter uses `DarkWebAccentSurfaceBrush`, a `DarkWebAccentBrush` border and a 2 px left accent bar. Counts use `DarkWebAccentBrush`. Selection is presentation-only; clicking the active filter is a no-op.
- At the bottom of the sidebar, a bordered wallet box (`WindowBackgroundBrush` surface):
  - label `Wallet balance`;
  - live balance in `AccentBrush`, formatted `$N2` from `GameView.Player.Money`;
  - line `<owned> of <total> programs owned`.
- Below the wallet box, static caption `Seller verified · no refunds` with a small `AccentBrush` dot.
- Sidebar content is wrapped in a vertical `ScrollViewer` so minimum-window height never clips the wallet or trust caption.

### 4.3 Main area

- Frame `Title`: `Program broker`.
- Top caption row inside the content area (scrolls with the list):
  - left: `LIVE LISTINGS · PRICE ASCENDING` in `DarkWebAccentBrush` uppercase mono with a small dot;
  - right: `PERMANENT UNLOCKS · BOUND TO THIS ACCOUNT` in secondary uppercase mono.
- Listing occupies the remaining content height and scrolls vertically only (`ScrollViewer` with horizontal scrolling disabled). Seven rows fit without scrolling at 1200×800; extra or future offers scroll.
- Footer uses `StatusText` on the left and a `Price ↑` sort indicator in the actions slot on the right.

### 4.4 Program listing rows

Rows are reconciled by program `Id` and ordered by `Price` ascending, then `Name` ascending (case-insensitive), then `Id` ascending as a stable tie-break. There is no selected-row state and no detail pane; each row acts directly.

Each row is a bordered card (`WindowBackgroundBrush`, `PanelBorderBrush`, corner radius 4) with a 2 px left stripe in `DarkWebAccentBrush` (secondary for owned rows), and contains, left to right:

1. **Artwork:** 56×56 px image for the program ID from `Content/images/programs/<id>.png` (linked Presentation resource), rounded 4 px, on `ActivityScreenBrush`. It is decorative: not focusable, `IsHitTestVisible="False"` and left unnamed for accessibility. Owned rows dim the image (opacity 0.78). There is no fallback image; a missing resource leaves the image area empty.
2. **Information column:**
   - first line: program `Name` (Consolas, semi-bold), category tag from `ProgramCategory` (`NETWORK`, `PORT OPENER`, `ROOT`, `UTILITY`), and `OWNED` tag when owned; the name trims with an ellipsis and exposes the full name in a tooltip if space is tight;
   - second line: **theme line** from `ProgramOfferQueryResult.Tagline` (plain UI font, secondary color), trimming with ellipsis and full-text tooltip;
   - third line: **effect line** from `ProgramOfferQueryResult.Description` (small muted mono), trimming with ellipsis and full-text tooltip.
3. **Action column (right-aligned, min width ~104 px):** price (`$N0`, mono bold) and the Buy button directly beneath it, full column width.

Row background switches to `DarkWebAccentSurfaceBrush` on hover. Owned rows use an `AccentBrush`-toned border and show the owned tag.

### 4.5 Filtering

- Filter counts are always computed from the **full** catalog, not the current filtered view:
  - `All offers`: all offers;
  - `Network`: `Category == ProgramCategory.Network`;
  - `Port openers`: `Category == ProgramCategory.PortOpener`;
  - `Root`: `Category == ProgramCategory.Root`;
  - `Owned`: offers where `IsOwned` is true in the latest catalog.
- Counts refresh after every catalog load and purchase. Filters preserve the sorted order above.
- Clicking a filter updates the active highlight and the visible rows. Selecting a filter with no matching offers keeps the filter selected and shows an empty state in the list:
  - All offers empty: `No programs are available.`
  - Owned empty: `You do not own any programs yet.`
  - Other filters empty: `No programs match this filter.` with secondary line `Switch back to All offers.`
- `Utility`-category programs appear under All offers and Owned with the `UTILITY` tag; there is no separate Utility filter.

### 4.6 Row states and Buy action

Per-row state is derived from the latest catalog (`IsOwned`), live `GameView.Player.Money`, live `UnlockIds.HostControls`, and page `IsBusy`. Precedence: **Owned > Locked > Insufficient funds > Available**. While a purchase is in flight all Buy buttons are disabled; labels and visual state otherwise stay as computed.

| State | Price | Button label | Enabled | Tooltip / help text |
|---|---|---|---|---|
| Owned | Normal `PrimaryTextBrush` | `Acquired` | No | `Already owned.` |
| Host controls missing | Normal | `Locked` | No | `Requires host controls (host.controls).` |
| Insufficient live money | `DangerBrush` | `Can't afford` | No | `Need $<shortfall:N0> more.` (shortfall = price − live money) |
| Available | Normal | `Buy` | Yes | `Buy <Name> for $<price:N0>.` |
| Purchase in flight | Current | Current | No | `Busy.` |

- State presentation is updated **in place** on existing `ProgramListingViewModel` instances (D5): changing money or unlocks on a view delivery updates the existing row's affordability/label/tooltip/price colour and the existing bound Buy button's `IsEnabled`; no row or button is recreated, no collection Reset/Replace occurs, and no catalog query is issued.
- Enabled Buy uses an accent-outlined button; hover fills `AccentBrush`; keyboard focus uses `PrimaryTextBrush` focus treatment. Disabled owned/insufficient states keep readable text with the disabled opacity.
- Clicking Buy (or invoking the command) submits `new PurchaseProgramCommand(offer.Id)` through the base `StartAsync` helper as `Actor.Ui`, so status, busy state, generation and runtime guards are shared. Disabled or duplicate clicks do nothing.
- Success status: `"<Name> acquired for $<Price:N0>."` from `ProgramPurchaseResult` (for example `NUKE acquired for $100.`). The command helper triggers a catalog reload; the row becomes Owned, wallet and counts update, and if `network-map` was purchased the shell's unlock projection makes the Network Map rail entry appear immediately.
- Rejection or exception text from Core is written to the status line unchanged (for example `SQLInject costs $1,500,000.`). No optimistic money, ownership or row mutation occurs before a successful command result; live view updates then reconcile the row.

### 4.7 Status and empty catalog

`ContextStatus` is shown whenever there is no page status:

1. catalog empty: `No programs are available.`;
2. `host.controls` missing: `Purchasing locked: requires host controls (host.controls).`;
3. otherwise: `<owned> of <total> programs owned. Balance $<money:N2>.` (for example `2 of 7 programs owned. Balance $142,650.00.`).

Page status from the latest purchase, rejection or load error always overrides context status; activation clears stale page status and restores context status. Context status and wallet update on every money/ownership/view change without re-querying. If the catalog query fails, the base load error handling writes the message to the status line and the list stays empty with the All offers empty state.

## 5. Behaviour and data flow

- `DarkWebPageViewModel` derives from `EnhancedQueryPageViewModel` and owns one query: `GetProgramCatalogQuery`. No gameplay command, rule or state mutation is added outside `PurchaseProgramCommand`.
- **Catalog load:** query offers (now carrying `Tagline` and `Category`), sort price/name/id, and reconcile the catalog and visible `Offers` collection by program ID in place. The active filter is preserved across refreshes; counts and the visible subset are recomputed.
- **View projection:** `ApplyView(GameView view)` stores live money and the unlock set (for `host.controls`), then updates existing rows' state and notifies properties in place (D5), along with wallet and context status. It never queries, never mutates game state and never recreates row/button collections on a view tick.
- **Events:** `OnGameEvent` requests a reload for `ProgramPurchased` and `UnlockGranted`. The base already reloads on activation, command success, effective-unlock changes, `PrestigeCompleted` and runtime replacement.
- **Runtime replacement:** `OnRuntimeReplaced` clears rows, catalog, money/unlocks, counts, wallet, context status and resets the active filter to `All offers`, then the base reloads. **Prestige (same runtime):** base invalidates in-flight loads and reloads; keep the active filter and reconcile rows.
- **Deactivation/disposal:** base guards drop late query and command results; no timers or subscriptions are added beyond the base event/view subscriptions.
- **Commands:** `SelectFilterCommand(ProgramFilterOptionViewModel)` and `BuyCommand(ProgramListingViewModel)`; Buy routes through `StartAsync`. All mutations stay in Core as typed commands.
- **No WPF types in view models:** artwork is resolved in the view layer from the program ID; view models expose only plain data and strings.

### 5.1 View-model and helper responsibilities

| Type | Responsibility |
|---|---|
| `DarkWebPageViewModel` | Lifecycle, catalog load/reconciliation, active filter, counts, wallet, live money/unlocks, buy command, status/context status |
| `ProgramListingViewModel` | One row: id, name, category label, tagline, effect description, price text, owned/locked/affordable/busy state, button label/tooltip; observable properties updated in place |
| `ProgramFilterOptionViewModel` | Filter identity, label, count, selected state |
| `ProgramListingAdvisor` | Pure helpers: category display labels, money/price formatting, shortfall, button state/label/tooltip precedence, empty-state copy |
| `ProgramIdToArtConverter` (view layer) | Maps program ID to cached, frozen `BitmapImage` resource at `Interfaces/Enhanced/Resources/Programs/<id>.png`; no fallback image |

## 6. Content, Core contract and artwork

### 6.1 Content schema

Each entry in `Content/programs.json` gains two required fields: `tagline` (short theme text) and `category` (`network`, `portOpener`, `root` or `utility`, matching the `ProgramCategory` enum through the existing camelCase enum converter). `description` remains the effect line. The manifest `formatVersion` stays `5`: the checked-in pack is updated atomically and old packs missing the new fields fail validation rather than being supported.

| Program ID | Category (JSON value) | Tagline |
|---|---|---|
| `network-map` | `network` | `See the whole board.` |
| `nuke` | `root` | `One key. Every door.` |
| `brutessh` | `portOpener` | `Force the front door.` |
| `ftpcrack` | `portOpener` | `Break the file vault.` |
| `relaysmtp` | `portOpener` | `Bounce the mail relay.` |
| `httpworm` | `portOpener` | `Crawl every web port.` |
| `sqlinject` | `portOpener` | `Poison the database.` |

Example updated entry:

```json
{
  "id": "nuke",
  "name": "NUKE",
  "description": "Grants the ability to gain root access after opening enough ports.",
  "tagline": "One key. Every door.",
  "category": "root",
  "price": 100,
  "effects": [{ "kind": "grantUnlock", "unlockId": "action.nuke" }]
}
```

### 6.2 Core contract changes

`NullByte.Core/Gameplay/Programs/ProgramCategory.cs` (new):

```csharp
public enum ProgramCategory
{
    Network,
    PortOpener,
    Root,
    Utility
}
```

- `ProgramDefinition` appends `string Tagline` and `ProgramCategory Category` to its positional record; update the `ContentLoader.MapProgram` construction and Core test fixtures (`Infrastructure/TestContent.cs`, any `new ProgramDefinition` in tests).
- `ContentDocuments.ProgramDocument` gains `required string Tagline` and `required ProgramCategory Category`; `ContentLoader.MapProgram` reads both and requires a non-empty tagline.
- `GameContent.ValidateProgramContent` rejects missing/whitespace taglines and undefined categories with `ArgumentException` naming the field and program ID.
- `ProgramOfferQueryResult` appends `string Tagline` and `ProgramCategory Category`; `ProgramHandlers.Handle(GetProgramCatalogQuery)` populates them from the definition. Existing fields and order stay unchanged apart from the appended fields.
- Terminal `programs` output, `PurchaseProgramCommand`, availability, prices, effects, saves and snapshots are unchanged. Core/ContentLoader tests cover loading the checked-in pack and rejecting missing/invalid tagline or category; `NetworkServerModelTests` verifies the catalog query reports both new fields.
- Other Core fixtures that construct `ProgramDefinition`/`ProgramOfferQueryResult` are updated with new values; no compatibility constructor is added.

### 6.3 Artwork resources

- Add seven 256×256 PNG files rendered from the mockup SVGs: `Content/images/programs/nuke.png`, `network-map.png`, `brutessh.png`, `ftpcrack.png`, `relaysmtp.png`, `httpworm.png`, `sqlinject.png`. No `default.png` and no fallback art.
- Link them as WPF resources into `NullByte.Presentation/Interfaces/Enhanced/Resources/Programs/` from `NullByte.Presentation.csproj` (for example a wildcard `Resource` include over `../Content/images/programs/*.png` with `Link` metadata; keep `Content/images/programs` the checked-in source).
- The view resolves `/NullByte;component/Interfaces/Enhanced/Resources/Programs/<program-id>.png`; `ProgramIdToArtConverter` caches frozen `BitmapImage` instances per ID. Program IDs are already validated as non-empty trimmed content IDs, so the file name is the exact ID.
- A content completeness test enumerates `ContentLoader.LoadDefault().Content.Programs` and asserts a matching PNG exists and can be loaded from resources for every program. This replaces fallback behaviour; a missing file is a test failure.

## 7. Architecture and files

```text
Content/
├── programs.json                               tagline + category on all 7 entries
└── images/programs/*.png                       seven 256x256 PNG thumbnails

NullByte.Core/
├── Content/ProgramDefinition.cs                Tagline, Category
├── Content/GameContent.cs                      validate tagline/category
├── Gameplay/Programs/ProgramCategory.cs        new enum
├── Gameplay/Programs/ProgramQueryResults.cs    Tagline, Category
└── Gameplay/Programs/ProgramHandlers.cs        populate new fields

NullByte.Presentation/
├── Content/ContentDocuments.cs                 ProgramDocument fields
├── Content/ContentLoader.cs                    MapProgram fields
├── NullByte.Presentation.csproj                PNG Resource links
├── Interfaces/Enhanced/Resources/
│   ├── EnhancedTheme.xaml                      DarkWebAccentBrush, DarkWebAccentSurfaceBrush
│   └── DarkWebPageStyles.xaml                  filter button, listing row, buy button, tags, wallet styles
├── Interfaces/Enhanced/ViewModels/DarkWeb/
│   ├── DarkWebPageViewModel.cs
│   ├── ProgramListingViewModel.cs
│   ├── ProgramFilterOptionViewModel.cs
│   └── ProgramListingAdvisor.cs
├── Interfaces/Enhanced/Views/DarkWeb/
│   ├── DarkWebPageView.xaml(.cs)
│   └── ProgramIdToArtConverter.cs
├── Interfaces/Enhanced/ViewModels/EnhancedShellViewModel.cs
└── Interfaces/Enhanced/Views/EnhancedShellView.xaml

Docs/WPF.md                                       Enhanced Dark Web section
Docs/GAMEPLAY.md                                  program content tagline/category note
NullByte.Core.Tests/                              content/query contract tests + fixture updates
NullByte.Presentation.Tests/
├── ContentLoaderTests.cs                        tagline/category load/validation tests
├── DarkWeb/DarkWebPageViewModelTests.cs
├── DarkWeb/ProgramListingAdvisorTests.cs
├── DarkWeb/DarkWebContentTests.cs               tagline/category + PNG completeness
├── Views/DarkWebPageViewTests.cs
└── ViewModels/...                               shell navigation tests added/updated
```

No changes to `NullByte.ScriptApi`, `NullByte.Scripting`, saves, settings, terminal commands or the Classic shell. No new NuGet packages.

## 8. Accessibility and layout

- Filter buttons and Buy buttons are keyboard-focusable with visible focus treatment; tab order is sidebar filters, then each row's Buy button top to bottom.
- Filter automation name includes label and count, for example `All offers, 7 programs`; selected state uses `AutomationProperties.ItemStatus` / equivalent readable state.
- Each row exposes a concise automation summary (`Name, category, owned/price/action state`), and the Buy button's name and help text state its action or disabled reason in words (`Buy NUKE for $100`, `Acquired - already owned`, `Can't afford - need $9,000 more`, `Locked - requires host controls`).
- No state is colour-only: owned tag + `Acquired`, price in danger + `Can't afford`, locked button text and tooltip, status line text.
- Program artwork is decorative: not focusable, not hit-testable and unnamed for automation; all information is in adjacent text.
- At 1200×800: the frame sidebar is 190 px and the list content column is roughly 470 px; row names, theme and effect lines trim with tooltips rather than clipping or forcing horizontal scrolling; sidebar and list scroll vertically only. Existing reduced-motion rules are unaffected; no new animation is added.

## 9. Acceptance criteria

- **AC-01 (navigation):** Dark Web appears always visible between Network Map and Botnet in the rail, opens the Program broker page via its command, restores through previous-page paths, deactivates/disposes with the shell, and is disabled while focused activity blocks navigation (falling back to Workspace if blocking begins on Dark Web).
- **AC-02 (layout and identity):** The page uses `ActivityPageFrame` with the DARKWEB sidebar brand/subtitle, five filter buttons, wallet box, trust caption, `Program broker` title, caption row, `Price ↑` footer indicator and unchanged right Overview; colours come only from theme brushes including the two new Dark Web brushes.
- **AC-03 (catalog rows and content contract):** Every program in `Content/programs.json` has a non-empty tagline and defined category, and the catalog query exposes them; offers render from `GetProgramCatalogQuery` sorted price/name/id with its PNG artwork, name, category tag, owned tag, tagline, description, price and Buy action; rows reconcile in place by ID; every checked-in program has a matching PNG resource and artwork is decorative; no fallback art or metadata exists.
- **AC-04 (purchase and in-place updates):** The Buy state matrix matches §4.6 using live money and `host.controls`; enabled Buy submits `PurchaseProgramCommand(id)` as `Actor.Ui`; success shows `"<Name> acquired for $<Price:N0>."`, reloads and updates rows/wallet/counts; rejection/exception text is shown unchanged with no optimistic mutation; duplicate/busy clicks are ignored; buying Network Map makes the Network Map rail entry appear; view-delivery affordability changes update existing row/button instances and raise property changes without recreating rows, buttons or re-querying.
- **AC-05 (filters):** All five filters show full-catalog counts, filter the list by category/ownership while preserving sort order, update counts after purchases, keep the selected filter with the specified empty message when nothing matches, and reset to All offers on runtime replacement while surviving page switches and prestige.
- **AC-06 (status and wallet):** Wallet and owned count update live from `GameView`; context status follows the precedence in §4.7; purchase status overrides context until cleared; context updates on view changes without a catalog query.
- **AC-07 (lifecycle):** Activation loads once through the base coordinator; `ProgramPurchased` and `UnlockGranted` trigger reloads; runtime replacement clears prior state; stale query/command results after deactivation, disposal, replacement or newer generation are dropped.
- **AC-08 (accessibility and minimum layout):** Keyboard focus, automation names/help text and decorative-art treatment match §8; at 1200×800 no horizontal scrollbar or clipping occurs; seven rows fit and only the list/sidebar scroll vertically.
- **AC-09 (no regression):** Terminal `programs` / `buy` output and behavior, Core program purchase rules, other Enhanced pages, Classic shell, saves and settings remain unchanged.

## 10. Verification and documentation

| Area | Tests |
|---|---|
| Core/content | `ProgramCategory`/tagline load from checked-in `programs.json`; missing/blank tagline and undefined category rejected; catalog query reports tagline/category; terminal `programs` output unchanged; existing Core program tests pass with updated fixtures |
| Content loader | Checked-in content exposes tagline/category for all seven programs; temporary content missing tagline/category is rejected; PNG completeness test for every checked-in program |
| Advisor | Money/shortfall formatting; category display labels; button state/label/tooltip precedence; empty-state messages |
| Page view model | Load/sort/reconcile; full-catalog counts; each filter and empty states; live affordability and `host.controls` lock update existing row instances in place with property-change notifications and no collection reset/requery; Buy command arguments as `Actor.Ui`; success/rejection/exception status; reload triggers on purchase/unlock events; busy/duplicate suppression; runtime replacement and prestige state rules; stale/disposed results; status/context precedence; wallet text |
| View | XAML structure includes sidebar filters, wallet, caption, rows with `Image` + tagline/description + price + Buy button; automation names/help text; owned/locked/unaffordable/busy triggers; decorative artwork; layout at 1200×800 has no horizontal clipping and all seven rows fit |
| Shell | Dark Web rail visibility/order/icon; command enablement; blocking rules; activation/deactivation/disposal; return from System/Network Map; unlock change showing Network Map after purchase |

Run after implementation:

```powershell
dotnet test NullByte.Core.Tests
dotnet test NullByte.Presentation.Tests
dotnet test NullByte.slnx
dotnet build NullByte.slnx
dotnet format NullByte.slnx --verify-no-changes --severity warn
```

Update `Docs/WPF.md` with one Enhanced Dark Web section covering navigation, broker layout, content-owned tagline/category, artwork, purchase rules, in-place updates, filters and status behaviour. Add one sentence to the `Docs/GAMEPLAY.md` Program bullet noting that program content carries a display tagline and category for the Enhanced Dark Web page. Do not launch the WPF application for visual inspection; that remains the user's responsibility.

## 11. Open questions and risks

- **No blocking open questions.** D1–D6 are approved; the tagline copy in §6.1 is the proposed content text.
- **Sidebar width difference:** The mockup uses a 168 px sidebar while `ActivityPageFrame` is 190 px. This narrows the listing column to roughly 470 px at 1200×800; ellipsis + tooltip and view layout tests cover it, but visual review is recommended.
- **In-place update discipline:** Updating per tick must not use collection Reset/Replace or rebuild row/button templates; the view-model tests must assert existing row instances and property notifications rather than only final text.
- **No fallback artwork:** A program added to content without its PNG is caught by the content completeness test; at runtime the image area stays empty rather than substituting generic art.
- **Future categories:** `Utility` exists for programs outside the three filter categories; adding a future filter category is a presentation + enum/content change.

## 12. Implementation tickets

Tracking: **T1–T5 complete** — Core tests 504/504, Presentation tests 781/781, full solution 1392/1392, build and format clean.

Suggested order: T1 -> T2 -> T3 -> T4 -> T5. T2 and T3 asset preparation can overlap once T1's contract shape is fixed, but T3's view tests depend on T2's bindable properties; T4 integrates after T2 and T3 are green.

### T1 — Add program tagline and category to content and Core query (Done)

- **Outcome:** Every program has authored `tagline` and `category`; `GetProgramCatalogQuery` exposes both; old/invalid content without them is rejected.
- **Scope:** `Content/programs.json` (all seven entries per §6.1); new `ProgramCategory` enum; `ProgramDefinition`, `GameContent` validation, `ProgramDocument`, `ContentLoader.MapProgram`, `ProgramOfferQueryResult`, `ProgramHandlers.Handle(GetProgramCatalogQuery)`; update Core fixtures/tests and `ContentLoaderTests`. Excludes PNG assets, page view model/view/shell, terminal changes.
- **Dependencies:** None.
- **Ownership:** `Content`, `NullByte.Core`, `NullByte.Presentation/Content`.
- **Acceptance criteria:** AC-03 (content/Core part), AC-09 for terminal catalog output.
- **Verification:** Core content/query tests including missing/blank tagline and undefined category; `ContentLoaderTests` checked-in load + failure cases; `dotnet test NullByte.Core.Tests` and `dotnet test NullByte.Presentation.Tests --filter ContentLoader` (or full project).
- **Documentation:** Add the `Docs/GAMEPLAY.md` Program bullet note about tagline/category.

### T2 — Implement Dark Web page view model and listing rules (Done)

- **Outcome:** WPF-free `DarkWebPageViewModel` loads the catalog, filters/sorts/counts, handles live in-place affordability and purchases, and satisfies all page behavior tests.
- **Scope:** `ViewModels/DarkWeb/DarkWebPageViewModel`, `ProgramListingViewModel`, `ProgramFilterOptionViewModel`, `ProgramListingAdvisor`; base lifecycle integration, event reloads, status/context, empty states, runtime replacement/prestige, in-place update without row/button recreation, `PurchaseProgramCommand` via `StartAsync`. Excludes view/XAML, styles, shell wiring, artwork files.
- **Dependencies:** T1.
- **Ownership:** `NullByte.Presentation` view models only.
- **Acceptance criteria:** AC-04 (behavior/in-place part), AC-05, AC-06, AC-07; AC-03 sorting/reconciliation part.
- **Verification:** `NullByte.Presentation.Tests/DarkWeb/DarkWebPageViewModelTests.cs` and `ProgramListingAdvisorTests.cs` using `FakeGame`; assert live view updates keep the same row instances and raise property changes without re-querying; full `NullByte.Presentation.Tests`.
- **Documentation:** None yet beyond XML/code comments (view docs in T3/T5).

### T3 — Build the Program broker view, styles and program artwork (Done)

- **Outcome:** A standalone `DarkWebPageView` renders the Option B broker layout with artwork, states, accessibility and the 1200×800 layout; all program PNGs are checked in and loadable.
- **Scope:** Add `Content/images/programs/*.png` (seven 256×256 PNGs from the mockup SVGs) and `NullByte.Presentation.csproj` resource links; add `DarkWebAccentBrush`/`DarkWebAccentSurfaceBrush`; add `DarkWebPageStyles.xaml`; add `DarkWebPageView.xaml(.cs)` and `ProgramIdToArtConverter`; view tests and the content/PNG completeness test. Excludes shell integration and navigation.
- **Dependencies:** T1 (query fields), T2 (bindable VM shape).
- **Ownership:** `NullByte.Presentation` views/resources + `Content/images/programs`.
- **Acceptance criteria:** AC-02, AC-08; AC-03 artwork rendering/completeness; AC-04/AC-05/AC-06 presentation triggers.
- **Verification:** `DarkWebPageViewTests` (structure, automation names/help text, state triggers, decorative images, 1200×800 layout); `DarkWebContentTests` (PNG exists and loads for every checked-in program); `dotnet test NullByte.Presentation.Tests`.
- **Documentation:** None yet beyond view-local comments (covered in T5).

### T4 — Integrate Dark Web into the Enhanced shell (Done)

- **Outcome:** Dark Web is an always-visible rail entry between Network Map and Botnet, navigates to the hosted page, and follows shell blocking/lifecycle rules.
- **Scope:** `EnhancedPage.DarkWeb`; `EnhancedShellViewModel` page/command/visibility/navigation/deactivation/activation/disposal and `CanShow` blocking behavior; `EnhancedShellView` rail tab (`VenetianMask`) and centre page host. Excludes page behavior/view changes.
- **Dependencies:** T2, T3.
- **Ownership:** `NullByte.Presentation` shell + shell tests.
- **Acceptance criteria:** AC-01; AC-09 shell regression coverage; plus AC-04 unlock-to-Network-Map rail appearance test at shell level.
- **Verification:** Shell tests for rail order/visibility/icon, command enablement, focused-activity blocking/fallback, return from System/Network Map, disposal; `dotnet test NullByte.Presentation.Tests` and existing shell tests unchanged or updated only for the new tab.
- **Documentation:** Draft `Docs/WPF.md` Dark Web shell/behaviour paragraph (can be completed in T5).

### T5 — Complete documentation and run full verification (Done)

- **Outcome:** The owning docs describe the implemented page and content contract; all acceptance criteria are verified by the full suite, build and format checks.
- **Scope:** Finish `Docs/WPF.md` Enhanced Dark Web section (layout, filters, metadata/art lookup, in-place updates, purchase/status rules, shell); confirm `Docs/GAMEPLAY.md` content note; walk AC-01..AC-09 and record any fixes needed; run full verification commands. Excludes new features.
- **Dependencies:** T1, T2, T3, T4.
- **Ownership:** `Docs/` plus any small fixes surfaced by verification.
- **Acceptance criteria:** All AC-01..AC-09 verified; clean test/build/format.
- **Verification:** `dotnet test NullByte.Core.Tests`, `dotnet test NullByte.Presentation.Tests`, `dotnet test NullByte.slnx`, `dotnet build NullByte.slnx`, `dotnet format NullByte.slnx --verify-no-changes --severity warn`.
- **Documentation:** `Docs/WPF.md` and `Docs/GAMEPLAY.md` complete.

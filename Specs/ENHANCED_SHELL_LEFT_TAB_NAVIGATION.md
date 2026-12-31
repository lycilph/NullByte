# Enhanced Shell Left-Tab Navigation

> **Historical:** Retained for design history only. This file is not an active specification; current behavior is documented in `Docs/`.

**Status:** Historical — implemented
**Owning project:** `NullByte.Presentation`
**Scope:** Promote Botnet and Cloud servers from Enhanced workspace tabs to top-level pages in the left panel, turn the left panel navigation into a single-selection vertical tab control with a visible current page, and move the session clock into the left rail.
**Visual reference:** [Approved mockup](../mockups/enhanced-shell-navigation.html), `Proposed` layout.

## 1. Context and problem

The Enhanced shell is a three-column workspace: a 220 px left menu, a flexible centre page, and a 260 px right Overview panel. The left menu currently shows a static `NULLBYTE` / `Workspace` header with two plain navigation buttons (`Workspace`, `Settings`) and no selected state. The centre page is either the Workspace page, whose own tabs are `TERMINAL`, `JOURNAL`, `BOTNET` and `CLOUD`, or the Settings page.

This creates three usability problems:

- Botnet and Cloud servers are top-level management areas in practice, but they are nested under Workspace and are not reachable directly from the main navigation.
- The left menu never shows which page is active, so the current page selection is not visible.
- Session elapsed time lives in the Workspace tab strip and disappears on Settings; once Botnet and Cloud become top-level pages, keeping the clock there would hide it on three of the four pages.

The approved mockup moves Botnet and Cloud servers into the left panel as top-level tabs beside Workspace, keeps Settings pinned at the bottom, gives every left-tab a visible selected state, reduces the Workspace tab strip to Terminal and Journal, and moves the session clock into the left rail footer.

## 2. Goals and non-goals

### Goals

- Turn the Enhanced left panel into a single-selection vertical tab control with four destinations: Workspace, Botnet, Cloud servers and Settings.
- Make the selected destination unmistakable in every state, including while Settings is active.
- Host Botnet and Cloud servers as top-level centre pages using the existing Enhanced page views and view models, leaving Workspace with only Terminal and Journal.
- Keep session elapsed time visible on every Enhanced page by moving it to the left rail footer.
- Preserve existing behaviour for terminal state, journal tracking, Botnet activation, Cloud server management, Settings, interface switching, session replacement, disposal and focused-activity blocking.
- Keep the change entirely inside `NullByte.Presentation`, with no domain, gameplay, persistence or settings changes.

### Non-goals

- Redesigning the contents of the Botnet, Cloud servers, Settings, Journal or Overview views.
- Changing Botnet, Cloud server, terminal, journal, activity, Settings or interface rules and messages.
- Changing the Classic shell or the shared `TerminalSurface` interaction model.
- Adding new keyboard shortcuts, arrow-key tab navigation or a persisted selected-page preference.
- Changing the three-column layout, panel widths or the right Overview panel.
- Adding packages, project references or new architectural mechanisms.

## 3. User-visible behavior

### 3.1 Left-rail tab control

- The left rail shows the brand header `NULLBYTE` with a secondary `ENHANCED INTERFACE` label. The old static `Workspace` subtitle is removed.
- A top navigation group contains three full-width vertical tabs, in this order: `Workspace`, `Botnet`, `Cloud servers`.
- `Settings` is pinned to the bottom of the left rail in the same tab style, separated from the main group by the rail footer.
- Exactly one of the four tabs is selected at a time. The shell opens on `Workspace`, with the Workspace Terminal tab active.
- The selected tab has:
  - a 3 px green accent bar along its left edge;
  - a green-tinted row background that fades toward the right;
  - an accent-coloured icon;
  - a brighter, bold label compared with unselected tabs.
- Unselected tabs use the secondary text colour and a muted icon. Hover uses the existing navigation hover surface and brightens the icon and label. The selected state is never conveyed by colour alone: the accent bar, weight and surface change together.
- Each tab has a 16 px line icon matching its destination: Workspace, Botnet, Cloud and Settings.
- Disabled tabs keep their layout but are visibly dimmed and cannot be activated.
- The brand, top tabs, session footer and Settings tab remain visible without clipping or overlap at the supported 1200 x 800 minimum window size.

### 3.2 Page content

- The centre column hosts exactly one top-level page at a time:
  - **Workspace** - the shared terminal surface, or the journal view when its Journal tab is active;
  - **Botnet** - the existing `EnhancedBotnetView`;
  - **Cloud servers** - the existing `EnhancedCloudServersView`;
  - **Settings** - the existing `EnhancedSettingsView`.
- Botnet and Cloud servers are rendered directly as centre pages. They no longer show the Workspace tab strip above their content.
- The Workspace page's top strip contains only `TERMINAL` and `JOURNAL`.
  - Terminal keeps its accent LED marker.
  - Journal keeps its unseen-entry dot while unseen entries exist; opening Journal marks them seen through the existing `MarkNarrativeSeenCommand` as `Actor.Ui`.
  - The strip keeps its divider and active underline styling.
- Existing page headings and content stay as they are: Botnet keeps its `BOTNET` heading, summary and node list; Cloud servers keeps its `CLOUD SERVERS` heading, summary cards, purchase form and owned-server list; Settings keeps its `Settings` title and cards.
- The right Overview panel remains visible and unchanged on all four pages, including quick save, activity and hacking progress.
- Switching pages must not recreate the session or terminal, clear terminal output/input/history, reset the Journal tab, discard Cloud server rename drafts or purchase fields, or reset an in-progress Settings new-game confirmation.
- Navigating between pages preserves scroll position and view state because the page views stay instantiated and are shown or hidden rather than rebuilt.

### 3.3 Session clock

- The left rail footer above Settings shows `LOCAL SESSION`, the existing clock glyph and the session elapsed time.
- Elapsed time uses the existing formatting (`mm:ss`, switching to `hh:mm:ss` after one hour) and continues to update from the game clock on every page.
- The existing elapsed-time display in the Workspace tab strip is removed, so the clock is not duplicated.
- The clock remains visible while focused activity blocks navigation.

### 3.4 Focused-activity blocking

Focused activity continues to block the terminal and disable navigation away from the terminal surface, but now spans the full left-rail tab set:

- When a focused activity starts while Botnet, Cloud servers or Settings is selected, the shell switches to Workspace and the Workspace page switches to Terminal. Botnet is deactivated.
- When a focused activity starts while Workspace is already selected on Journal, the Workspace page switches to Terminal as it does today.
- While blocking, the Botnet, Cloud servers and Settings commands are disabled and cannot change the selected page. The Workspace tab remains selected and keeps the focused-activity panel with its `BACKGROUND` and `STOP` actions available.
- The Terminal and Journal tabs stay disabled while blocking, matching current behaviour.
- If a focused activity is already active when the Enhanced shell is created or restored, the shell starts on Workspace with Terminal active and all non-Workspace destinations disabled.
- When blocking ends, Botnet, Cloud servers and Settings become available again. The shell stays on Workspace with Terminal active until the player selects another destination.

### 3.5 Botnet and cloud server lifecycle

- Selecting Botnet makes it the selected page, then activates the Botnet view model so node details are queried and refreshed, as opening the old Botnet tab did.
- Leaving Botnet for Workspace, Cloud servers or Settings deactivates the Botnet view model and stops further detail refreshes. Selecting Botnet again activates and refreshes it again.
- Starting a focused activity while Botnet is selected deactivates Botnet before returning to Workspace.
- Cloud servers is always available with no unlock gate. Its view model keeps its existing view/session projection, purchase/upgrade/rename behaviour, draft preservation, stale-result handling and session/prestige refresh. Selecting or leaving the page does not change that behaviour.
- The Botnet and Cloud server view models are owned by the Enhanced shell rather than the Workspace view model, so both are disposed when the Enhanced shell is disposed.

### 3.6 Interface and session changes

- Switching between Classic and Enhanced does not recreate the Enhanced shell view model or reset its selected page, Workspace tab, clock or child view models.
- Load replacement, new game and prestige keep their existing session-aware refresh behaviour for Botnet, Cloud servers, Stats, Settings, Journal, interface fallback and the shared terminal.
- The Classic shell and its layout are unchanged.

## 4. Architecture and ownership

### 4.1 `EnhancedShellViewModel`

`EnhancedShellViewModel` becomes the owner of top-level navigation and of the pages that sit in the left rail:

- Extend `EnhancedPage` with Botnet and Cloud servers: `Workspace`, `Botnet`, `CloudServers`, `Settings`.
- Own page selection through `SelectedPage`, with page predicates for Workspace, Botnet, Cloud servers and Settings used by the view.
- Own the four navigation commands:
  - `ShowWorkspaceCommand` selects Workspace and is always executable.
  - `ShowBotnetCommand` selects Botnet and activates `Botnet`.
  - `ShowCloudServersCommand` selects Cloud servers.
  - `ShowSettingsCommand` selects Settings.
  - The last three share a `CanExecute` condition of `!Activity.IsBlocking`, guarded in the command body as well so disabled navigation cannot change the page.
- Own `Botnet` (`BotnetViewModel`) and `Cloud` (`CloudServersViewModel`) and dispose them with the existing child view models.
- Own the session elapsed-time projection and its display string, moved out of the Workspace view model.
- Coordinate blocking: when `Activity.IsBlocking` becomes true, deactivate Botnet if needed, return `SelectedPage` to Workspace, and notify navigation command availability. When blocking ends, notify availability again without changing the selected page.
- Keep `Workspace`, `Stats` and `Settings` as child view models.
- Remove the shell's Settings-specific `CanOpenSettings` member in favour of the shared top-level navigation condition; replace obsolete Workspace-tab members rather than leaving compatibility aliases. Leave `EnhancedSettingsViewModel`'s unrelated `CanOpenSettings` member unchanged.

### 4.2 `EnhancedWorkspaceViewModel`

`EnhancedWorkspaceViewModel` shrinks to the Workspace page only:

- Retains `Terminal`, `Activity`, `Journal`, `Operation`, `IsTerminalTabActive`, `IsJournalTabActive`, `CanSwitchTabs`, `HasUnseenJournalEntries` and the Terminal/Journal tab commands.
- Retains journal unseen tracking and `MarkNarrativeSeenCommand` submission as `Actor.Ui` when Journal opens.
- Retains returning to Terminal and disabling Terminal/Journal switching while `Activity.IsBlocking`.
- Removes Botnet and Cloud server child ownership, their tab-active properties and commands, their views and their disposal.
- Removes elapsed-time projection and `ElapsedTimeDisplay`; that responsibility moves to the shell.

### 4.3 Views and resources

- `EnhancedShellView.xaml`:
  - keeps the 220 px left / flexible centre / 260 px right grid;
  - replaces the left header and buttons with the brand header, two navigation groups (top and bottom Settings) and the session footer;
  - binds tab selected styling to the shell page predicates and command execution to the four navigation commands;
  - keeps all four centre page views instantiated and toggles visibility so page state is preserved;
  - keeps the right Stats panel hosted on every page.
- `EnhancedWorkspaceView.xaml`:
  - removes Botnet and Cloud tabs, their tab styles, their page hosts and the elapsed-time display;
  - keeps only Terminal and Journal tabs and hosts the shared `TerminalSurface` and `EnhancedJournalView`.
- Shared left-tab styling belongs in `Resources/EnhancedStyles.xaml`, using brushes from `Resources/EnhancedTheme.xaml` and `DynamicResource` where theme-responsive. Any new selected-surface brush is added to `EnhancedTheme.xaml` rather than hard-coded in the view.
- `EnhancedShellView.xaml.cs` keeps its existing focus rule: `FocusActiveSurface` delegates to the Workspace view only when Workspace is selected. Botnet, Cloud servers and Settings do not redirect focus into the terminal.
- `EnhancedBotnetView.xaml` and `EnhancedCloudServersView.xaml` remain the page views with their existing view-model bindings; they are only re-parented in the shell page host.

### 4.4 Ownership boundaries

- All changes stay in `NullByte.Presentation` and its tests.
- View models continue to read immutable views through `ViewProjection` and submit typed commands as `Actor.Ui`; no mutable game state, new commands, new queries or new events are introduced.
- No WPF concepts enter view models. Views own active-tab visual triggers, icons, layout and visibility.
- Navigation is runtime-only UI state; it is not written to `PresentationSettings` or save snapshots.

## 5. Dependencies and migration

- No dependencies, packages, content changes, save-format changes or settings changes.
- The selected page is not persisted today and remains unpersisted.
- Existing Enhanced view-model members that move owners are updated in their callers and tests; no compatibility shims are added.

## 6. Implementation phases

1. **Navigation and ownership in view models**
   - Extend `EnhancedPage`; move Botnet, Cloud servers and elapsed time to `EnhancedShellViewModel`; slim `EnhancedWorkspaceViewModel`; implement shared navigation enablement, Botnet activation/deactivation and blocking coordination.
   - Update and extend view-model tests; existing Cloud server tests remain valid.
2. **Enhanced shell views and styles**
   - Rebuild the left rail, footer clock and centre page host in `EnhancedShellView`; restrict `EnhancedWorkspaceView` to Terminal and Journal; add shared left-tab styles and any theme brush.
   - Update `EnhancedShellView` code-behind only where existing focus behaviour depends on page selection.
3. **Verification and documentation**
   - Build and run the Presentation tests, then the full solution tests and format check; update `Docs/WPF.md`. Visual inspection against the approved mockup is performed by the user.

## 7. Acceptance criteria

- **AC-01:** A newly created Enhanced shell selects Workspace with Terminal active and exposes Botnet, Cloud servers and Settings as selectable pages.
- **AC-02:** Selecting each of the four tabs sets exactly one selected page, updates the corresponding page predicate, and shows the matching centre page. Selecting Settings does not show the Workspace strip.
- **AC-03:** The selected tab's visual triggers apply only to the current page for all four tabs, including Settings; unselected tabs have no active accent bar, tint or accent icon. Disabled tabs are dimmed.
- **AC-04:** The Workspace tab strip contains only Terminal and Journal. Opening Journal still marks unseen entries seen as `Actor.Ui`; the Journal unseen dot disappears after opening; Terminal/Journal switching still works outside blocking.
- **AC-05:** The session elapsed-time text is exposed by the shell, formats `mm:ss` and `hh:mm:ss` as before, updates while any page is selected, and is not displayed in the Workspace strip.
- **AC-06:** Starting a focused activity while on Botnet, Cloud servers or Settings returns the shell to Workspace and the Workspace page to Terminal, deactivates Botnet if it was active, and disables the Botnet, Cloud servers and Settings commands.
- **AC-07:** While blocking, executing a disabled navigation command does not leave Workspace; after blocking ends, the three non-Workspace commands become executable again and the shell remains on Workspace until the player navigates.
- **AC-08:** A shell created or restored while a focused activity is already active starts on Workspace/Terminal with non-Workspace navigation disabled.
- **AC-09:** Selecting Botnet activates it; leaving Botnet or entering blocking deactivates it; re-entering Botnet activates it again. Botnet summary/details still refresh through the existing session projection.
- **AC-10:** Cloud servers navigation has no unlock condition and the existing Cloud server view-model behaviour tests continue to pass unchanged; Cloud server state updates after session replacement/prestige remain correct.
- **AC-11:** The right Stats panel and all page views remain hosted on every top-level page; navigation does not recreate `TerminalSurface` or clear view-model drafts/state.
- **AC-12:** Disposing the Enhanced shell disposes Workspace, Botnet, Cloud servers, Stats and Settings subscriptions; later game updates do not change their exposed state.
- **AC-13:** Switching Classic/Enhanced retains the existing Enhanced shell instance, selected page, clock and shared terminal state. Classic shell behaviour is unchanged.
- **AC-14:** At the 1200 x 800 Enhanced window size, the brand, three top tabs, session footer and bottom Settings tab are all visible; the selected state matches the approved mockup (accent bar, tint, accent icon, bold brighter label) and hover/disabled states are visibly distinct.

## 8. Verification and documentation

- Update `NullByte.Presentation.Tests/ViewModels/EnhancedShellViewModelTests.cs` for four-page navigation, selection predicates, Botnet activation/deactivation, blocking from every start page and restored blocking, clock projection, shared terminal/Stats preservation and disposal.
- Update `NullByte.Presentation.Tests/ViewModels/EnhancedWorkspaceViewModelTests.cs` for the reduced Terminal/Journal surface, journal seen marking, blocking return to Terminal and elapsed-time removal.
- Keep `CloudServersViewModelTests` and `EnhancedJournalViewModelTests` passing; adjust any compile references only where ownership moved.
- Run `dotnet test NullByte.Presentation.Tests`, then `dotnet test NullByte.slnx`, `dotnet build NullByte.slnx` and `dotnet format NullByte.slnx --verify-no-changes --severity warn`. Report only commands actually run and their results.
- Update `Docs/WPF.md` where it describes the Enhanced shell layout, workspace tabs, page ownership and session clock.
- Do not launch the WPF app from the agent workflow. The user performs visual inspection against `mockups/enhanced-shell-navigation.html`.

## 9. Open questions and risks

No unresolved product questions: the mockup approved the tab grouping, Settings-at-bottom placement, selected styling and left-rail session clock.

Risks to watch during implementation:

- **Blocking coordination:** shell and Workspace view models both react to `ActivityPresenter.IsBlocking`; both must agree so no page remains reachable and Terminal is always visible when blocked. Cover each starting page and restored blocking in tests.
- **State lifetime:** moving Botnet/Cloud ownership must not break session replacement, prestige refresh, or disposal. Keep views instantiated and preserve existing session-aware tests.
- **WPF styling duplication:** four selected-state variations can drift; create shared tab styling and a single selected-surface brush rather than four unrelated styles.
- **Refactor fallout:** tests and the shell host reference the old Workspace tab properties and `CanOpenSettings`; update them with the ownership move rather than keeping obsolete compatibility members.

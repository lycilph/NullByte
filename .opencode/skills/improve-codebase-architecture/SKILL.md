---
name: improve-codebase-architecture
description: Scan the NullByte codebase for deepening opportunities, present them as a visual HTML report, then help the user explore whichever candidate they pick. Use when the user explicitly invokes @improve-codebase-architecture. Read-only; do not edit project files.
---

# Improve Codebase Architecture

Surface architectural friction and propose **deepening opportunities**: refactors that turn shallow modules into deep ones. The aim is testability and AI-navigability.

This is a read-only review informed by NullByte's architecture and domain docs. It writes only a temporary HTML report; it does not change project code, docs, specs, or branches.

Briefly explain what you are doing as you work so the user can follow the exploration.

## Shared vocabulary

Use this shared design vocabulary exactly in every suggestion. Do not drift into "component," "service," "API," or "boundary."

- **Module**: anything with an interface and an implementation. Scale-agnostic: a function, class, project, or tier-spanning slice.
- **Interface**: everything a caller must know to use the module correctly: type signature, invariants, ordering constraints, error modes, configuration, and performance characteristics.
- **Implementation**: the body of code inside a module. Use **adapter** when the seam is the topic and implementation otherwise.
- **Depth**: leverage at the interface. A module is **deep** when a lot of behaviour sits behind a small interface, **shallow** when the interface is nearly as complex as the implementation.
- **Seam**: a place where behaviour can be altered without editing that place; where a module's interface lives.
- **Adapter**: a concrete thing satisfying an interface at a seam. One adapter means a hypothetical seam; two adapters mean a real one.
- **Leverage**: what callers get from depth: more capability per unit of interface.
- **Locality**: what maintainers get from depth: change, bugs, knowledge, and verification concentrate in one place.

Apply these principles:

- **Deletion test**: imagine deleting the module. If complexity vanishes, it was a pass-through; if complexity reappears across callers, it was earning its keep.
- **The interface is the test surface**: callers and tests cross the same seam.
- **Accept dependencies, don't create them**; prefer returning results over side effects; keep the surface area small.
- **Depth is a property of the interface**, not a line-count ratio. A deep module may have internal seams private to its implementation.

## 1. Explore

**Scope before you scan: YAGNI.** Deepening a module pays off by making future changes to it easier, so put extra weight on code that has recently changed. Decide *where* to look before you look:

1. Read `AGENTS.md` and the relevant living docs: `Docs/ARCHITECTURE.md`, `Docs/GAMEPLAY.md`, `Docs/DEVELOPMENT.md`, `Docs/WPF.md`, and `Docs/DESIGN.md` as relevant. Treat `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md` and the hard invariants as settled constraints, not targets to re-litigate.
2. If the user named a direction (a module, project, subsystem, pain point), take it and skip the inference below.
3. Otherwise, walk back a good stretch of commit history (`git log --oneline`) to find hot spots: files and areas that keep changing, and let those pull attention first. If changes are scattered with no clear hot spot, widen the net.

Then spawn a fresh-context sub-agent to walk the codebase. Don't follow rigid heuristics; explore organically and note where understanding is hard:

- Where does understanding one concept require bouncing between many small modules?
- Where are modules **shallow**, with an interface nearly as complex as the implementation?
- Where have pure functions been extracted for testability while real bugs hide in how they're called (no **locality**)?
- Where do tightly-coupled modules leak across their seams?
- Which parts of the codebase are untested or hard to test through their current interface?
- Where do NullByte-specific invariants get bypassed or duplicated across callers? (Use `AGENTS.md` for the authoritative list; do not propose violating them.)

Apply the **deletion test** to anything you suspect is shallow: would deleting it concentrate complexity, or just move it? "Yes, concentrates" is the signal.

## 2. Present candidates as an HTML report

Write a self-contained HTML file to the OS temp directory so nothing lands in the repo. Resolve the temp directory from `$env:TEMP` on Windows (fallback `%TEMP%`), `$TMPDIR` on macOS/Linux (fallback `/tmp`), and write to `<tmpdir>/architecture-review-<timestamp>.html` so each run gets a fresh file. Open it for the user with the platform's default opener (`Start-Process` on Windows, `xdg-open` on Linux, `open` on macOS) unless the user prefers the path only, and tell them the absolute path.

The report uses **Tailwind via CDN** for layout/styling and **Mermaid via CDN** for graph-shaped diagrams. Mix Mermaid with hand-crafted CSS/SVG visuals: use Mermaid when relationships are graph-shaped (call graphs, dependencies, sequences), and hand-built divs/SVG for editorial visuals (mass diagrams, cross-sections, collapse animations). Each candidate gets a **before/after visualisation**. Be visual.

See [HTML-REPORT.md](HTML-REPORT.md) for the scaffold, diagram patterns, and styling guidance.

For each candidate, render a card with:

- **Files**: which files/modules are involved.
- **Problem**: why the current architecture is causing friction.
- **Solution**: plain English description of what would change.
- **Benefits**: explained in terms of locality and leverage, and how tests would improve.
- **Before / After diagram**: side-by-side, custom-drawn, illustrating the shallowness and the deepening.
- **Recommendation strength**: one of `Strong`, `Worth exploring`, `Speculative`, rendered as a badge.

End the report with a **Top recommendation** section: which candidate you'd tackle first and why.

Use NullByte's domain language from the living docs for domain names, and the shared vocabulary above for architecture. Prefer names that match existing code/docs concepts.

**Architecture conflicts**: if a candidate contradicts `AGENTS.md` hard invariants or settled architecture, only surface it when the friction is real enough to warrant discussion. Mark it clearly in the card (e.g. an amber callout: _"touches [invariant/architecture decision], but worth revisiting because…"_). Don't list theoretical refactors the architecture forbids.

Do NOT propose interfaces yet. After the file is written, ask the user: "Which of these would you like to explore?"

## 3. Grilling loop

Once the user picks a candidate, invoke the `grill-me` skill and walk the decision tree with them: constraints, dependencies, the shape of the deepened module, what sits behind the seam, what tests survive. Use the shared vocabulary throughout.

Keep the review read-only:

- Do not edit files, create branches, commit, push, or open a PR.
- If a decision crystallizes that belongs in a living doc or specification, note it and hand off to `grill-me` → `to-spec`; only update project docs when the user explicitly asks under the normal workflow.
- If the user rejects a candidate with a load-bearing reason that future reviews should not re-suggest, offer to capture it in the relevant specification or living doc (for example `Docs/ARCHITECTURE.md`), framed as: _"Want me to record this so future architecture reviews don't re-suggest it?"_ Only offer when the reason would genuinely help a future explorer; skip ephemeral ("not worth it right now") and self-evident reasons, and do not edit without the user's approval.
- If the user wants alternative interfaces for the deepened module, spawn parallel fresh-context sub-agents to design the interface several radically different ways, then compare on depth, locality, and seam placement before grilling further.

The goal is to arrive at a direction that can later be specified with `to-spec` and implemented with `implement`. Do not implement as part of this skill.

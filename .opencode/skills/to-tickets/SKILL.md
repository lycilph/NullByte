---
name: to-tickets
description: Break an approved NullByte specification into independently actionable implementation tasks. Use for multi-slice work or when the user explicitly invokes @to-tickets. Do not create GitHub issues unless the user asks.
---

# To Tickets

Translate an approved specification into a practical sequence of implementation tasks. The goal is to make dependencies, ownership, and completion conditions clear without fragmenting the work into trivial tickets.

Briefly explain what you are doing as you work so the user can follow the task breakdown.

## Before splitting

1. Read `AGENTS.md`, the approved specification, and only the relevant living docs.
2. Confirm that the specification is approved and sufficiently stable. If it is still a draft, return to `to-spec` rather than treating draft decisions as requirements.
3. Inspect the current code and tests when necessary to identify real boundaries and dependencies.

## Task design

Each task should state:

- **Outcome:** one coherent result and why it is needed.
- **Scope:** included changes and explicit exclusions.
- **Dependencies:** prerequisite tasks or decisions; avoid artificial ordering.
- **Ownership:** likely project/layer and relevant contracts.
- **Acceptance criteria:** observable conditions for completion.
- **Verification:** focused tests and broader checks where appropriate.
- **Documentation:** owning doc/spec updates required by the task.

Split by coherent vertical slices where possible, not merely by file or technical layer. Keep tasks independently reviewable while preserving architecture and integration order. Identify cross-cutting work explicitly.

## Output and boundaries

- Present a numbered task sequence with dependency notes and a suggested implementation order.
- Call out risks, shared contracts, and integration points that could make parallel work unsafe.
- Keep the task breakdown consistent with the approved specification; flag any discovered gap instead of silently expanding scope.
- Do not create GitHub issues, project boards, branches, commits, or PRs unless separately requested.
- Do not begin implementation. Hand approved tasks to `implement` when the user asks to proceed.
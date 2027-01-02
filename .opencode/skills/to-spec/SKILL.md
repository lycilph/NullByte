---
name: to-spec
description: Turn a clarified and agreed NullByte idea into an implementation-ready specification. Use after requirements have been discussed, or when the user explicitly invokes @to-spec. Produce a reviewable spec and wait for approval before implementation.
---

# To Spec

Convert the agreed problem into a specification that is precise enough to guide implementation and verification. A specification describes **what** the system should do and the constraints on **how** it fits the architecture; it is not an excuse to design every implementation detail prematurely.

Briefly explain what you are doing as you work so the user can follow the specification drafting.

## Before drafting

1. Read `AGENTS.md` and the relevant living docs.
2. Review the current implementation and existing specs when needed to avoid contradicting the repository.
3. Reuse decisions already made in the conversation. Do not make the user repeat them.
4. If a material decision is unresolved, ask one focused question at a time or mark it explicitly as open. Do not invent agreement.

## Specification structure

Use the repository's existing specification conventions and location. Include the sections that add value for this change:

- **Status and scope:** draft/review status, owning milestone or area, and what this spec covers.
- **Context and problem:** current behavior and the problem being solved.
- **Goals and non-goals:** explicit boundaries.
- **User-visible behavior:** workflows, states, rules, and edge cases.
- **Architecture and ownership:** affected projects/layers, responsibilities, contracts, data flow, and relevant invariants. Keep this at the level needed to constrain a sound implementation.
- **Dependencies and migration:** only when applicable.
- **Implementation phases:** coherent slices with dependencies and intended outcomes.
- **Acceptance criteria:** observable, testable statements; include failure and boundary cases where relevant.
- **Verification and documentation:** expected tests, build/format checks, and owning docs to update.
- **Open questions and risks:** clearly separated from agreed requirements.

## Writing rules

- Follow the style and level of detail of nearby current specs; `Specs/` is the home for specifications.
- Prefer concrete behavior and testable language over vague words such as "properly", "intuitively", or "as expected".
- Do not copy implementation plans from unrelated specs. Tailor phases and criteria to this feature.
- Do not duplicate authoritative architecture or development rules; link to them and state feature-specific implications.
- Mark superseded material historical only when the user asks or the spec's lifecycle requires it. Do not create stale duplicate specs.
- Do not edit generated wiki output.

## Approval boundary

Present the proposed spec for review. Do not implement, create a feature branch, create tickets, commit, push, or open a PR until the user approves the spec and asks for the next step.

After approval, identify whether `to-tickets` is useful. Small changes can proceed directly to `implement`.
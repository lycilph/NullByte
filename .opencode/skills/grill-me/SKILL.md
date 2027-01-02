---
name: grill-me
description: Challenge and clarify a NullByte feature idea before it becomes a specification. Use when the user asks to think through an idea, explore requirements, or explicitly invokes @grill-me. Do not implement or edit project files.
---

# Grill Me

Help the user turn an initial idea into a well-understood problem. Be constructively critical: test assumptions, expose ambiguity, and identify decisions that would materially change the solution.

Briefly explain what you are doing as you work so the user can follow the clarification.

## Rules

- Start by understanding the desired outcome, not by proposing an implementation.
- Ask **one focused question at a time**. Prefer the question whose answer would most change the scope or design.
- Do not ask for information already present in the conversation, `AGENTS.md`, or relevant project docs.
- Challenge assumptions respectfully. Explain why a choice matters when the trade-off is not obvious.
- Explore users, use cases, expected behavior, edge cases, failure behavior, constraints, non-goals, and acceptance conditions as relevant; do not mechanically ask about every category.
- Distinguish confirmed requirements from assumptions and open decisions.
- Keep the discussion proportional. A small change should not become an architecture exercise.
- Do not write code, edit files, create branches, create issues, or commit.

## NullByte context

- Read `AGENTS.md` first when project constraints may affect the discussion.
- Consult only the living docs relevant to the idea. `AGENTS.md` maps task areas to their docs.
- Respect the current architecture and its hard invariants. Do not propose restoring removed legacy architecture or compatibility shims without an explicit request.
- For changes that cross project boundaries, identify the ownership and dependency implications rather than assuming any project can reference any other.

## Finish

When the idea is sufficiently clear, summarize:

1. The problem and intended outcome.
2. Agreed requirements and observable behavior.
3. Scope and explicit non-goals.
4. Remaining assumptions or decisions.
5. Whether the work is ready for `to-spec`.

Do not silently treat unanswered questions as approved decisions. Hand off to `to-spec` only when the user agrees the clarified direction.
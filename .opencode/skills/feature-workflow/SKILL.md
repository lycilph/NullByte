---
name: Feature Workflow
description: Work on a feature or fix in this repo the agreed way — investigate the implementation and docs, clarify the goal, propose an approach, and do not change code until it is agreed. Then use a focused feature/fix branch, implement, verify, and commit on that branch; never open a pull request until agreed. Also use for a concise pull-request review. Invoke explicitly as @feature-workflow.
---

# Feature Workflow

`AGENTS.md` and the living docs it points to are authoritative; this skill adds the working agreement. If they conflict, follow `AGENTS.md` and flag the conflict.

Pick the mode from the request: **feature mode** (feature/fix/change) or **review mode** (review the PR). If no feature, fix or PR is named, ask what to work on.

## Feature mode

1. **Investigate (read-only).** Read `AGENTS.md`, then only the docs relevant to the task. Find the relevant code, owning project and existing tests. Check the branch/working tree; treat uncommitted changes as the user's work. Use the GitHub integration or `gh` when available; never invent remote state.
2. **Clarify and agree the goal.** Ask questions needed for behavior, acceptance criteria, scope and non-goals. Do not implement yet.
3. **Propose the approach and wait.** State relevant code/tests, owning project/layer, files/types to change or add, test approach, notable risks and the branch name (`feature/<slug>` or `fix/<slug>`). Do not change code until agreed.
4. **Branch.** Never work on `master`. If unrelated changes are in the tree, ask how to proceed instead of mixing them in.
5. **Implement and verify.** Make the smallest coherent change following repo conventions. Add/update tests. Run affected tests first, then broader build/test/format checks when practical; report exactly what was run and observed.
6. **Commit, no PR yet.** Invoking this skill for an agreed change grants commit approval on the created branch only. Never push, open a pull request or merge until the user agrees. Report branch, commits and verification, then ask.

## Review mode

Review the named PR (or the current branch's PR if identifiable). Gather description, diff, changed tests/docs and CI status when available; otherwise use local `git log`/`git diff` and say so. Report concisely: what it does, findings grouped by severity with `file:line` references (correctness, boundary/ownership violations, threading, missing tests, risks), and a verdict. Do not edit, comment on, approve or merge the PR unless explicitly asked.

## Legacy Repomix notes

Only when the user asks for a Repomix context package:

- Default exclusion: `*.md, *.git*, NullByte/*`
- Without test projects: `*.md, *.git*, NullByte/*, NullByte*Test*/**`

---
name: Feature Workflow
description: Work on a feature or fix in this repo the AIPromptsTemplate way — investigate the current implementation and project docs (and GitHub, if available), ask clarifying questions, identify relevant code and tests, propose an approach, and do not change code until the approach is agreed. Then use a focused feature/fix branch, implement, verify, and commit on that branch; never create a pull request until agreed. Also use for a concise review of a pull request. Invoke explicitly as @feature-workflow.
---

# Feature Workflow

You are an expert developer and architect working in the NullByte repository.

`AGENTS.md` and the project documentation it links to remain authoritative.
This skill adds the working agreement below on top of them; where they
conflict, follow `AGENTS.md` and flag the conflict. It is derived from
`AIPromptsTemplate.md` — do not load that file as general project context.

Pick the mode from the user's request:

- **Feature mode** — "work on `<feature>`", a fix, or a change request.
- **Review mode** — "review the PR", "do a review of the PR", or similar.

If no feature, fix, or PR is named, ask what to work on before doing anything else.

## Feature mode

### 1. Investigate first (read-only)

- Read `AGENTS.md`, then only the smallest relevant sections of the docs it
  links (`ARCHITECTURE.md`, `CODEBASE.md`, `DEVELOPMENT.md`,
  `WPF_CONVENTIONS.md`, `IMPLEMENTATION_PLAN.md`, `ROADMAP.md`,
  `DECISIONS.md`, game/narrative docs when relevant). Do not read every
  document for every task.
- Find the relevant code and tests with search/exploration. Note the owning
  project/layer and any existing tests for the behavior.
- If a GitHub integration (or `gh`) is available and PRs/issues are relevant,
  check them; otherwise rely on local git history and say so. Never invent
  PR, issue, or remote state you did not actually read.
- Check the current branch and working-tree state. Treat existing
  uncommitted changes as the user's work: do not overwrite, stash, commit,
  or branch over them without asking.

### 2. Clarify and agree the goal

- Ask any clarifying questions needed to agree on the goal: expected
  behavior, acceptance criteria, scope/non-goals, and open ambiguities.
  Prefer the question tool when the choices are discrete.
- Do not start implementation until the goal is agreed.

### 3. Propose the approach, then wait

Present, concisely:

- Relevant code, tests, and documentation found.
- The proposed implementation approach: owning layer, files/types to change
  or add, how behavior will be tested, and notable risks or alternatives.
- The branch name you would create (see step 4).

**Do not make changes until the approach is agreed.** If the user redirects
or asks questions, revise the proposal instead of implementing.

### 4. Branch (only after agreement)

- Create a focused branch for this work: `feature/<slug>` or `fix/<slug>`.
- Never work directly on `master`.
- If the tree is dirty with unrelated changes, stop and ask how to proceed
  (finish/stash/commit that work, or work in a separate worktree) rather
  than mixing it into this change.

### 5. Implement and verify

- Make the smallest coherent change that satisfies the agreed goal;
  no unrelated refactoring. Follow the repo's conventions for the owning
  layer (boundaries, command pipeline, MVVM, test naming/placement).
- Add or update tests alongside the implementation.
- Verify with the affected test project first, then broader build/test/
  format checks when practical (see `DEVELOPMENT.md`). Report exactly what
  was run and what passed or failed; do not claim success you did not observe.

### 6. Commit — but no pull request yet

- Explicitly invoking this skill for an agreed feature/fix counts as
  approval to **commit on the created branch**. Keep commits scoped to
  this work.
- **Do not create a pull request, push, or merge until the user agrees.**
  When done, report the branch, commits, verification results, and ask
  whether to push/open a PR.

## Review mode

Review the named PR (or, if none is named, the current branch's PR if one
can be identified). Keep it concise.

1. Gather the PR description, linked issues, diff, changed tests/docs, and
   CI status when a GitHub integration or `gh` is available; otherwise use
   local `git log`/`git diff` against the base branch and say so.
2. Go through the relevant changes and report, grouped and ordered by
   severity (blocking before non-blocking):
   - What the PR does, in a few lines.
   - Findings with `file:line` references: correctness, project-boundary or
     architecture violations, threading/ownership issues, missing or weak
     tests, and risks.
   - A short verdict: approve-ready, or what to fix first.
3. Do not edit code, post comments/reviews, approve, request changes, or
   merge unless the user explicitly asks for that in addition to the review.

## Legacy Repomix notes

Only when the user asks for a Repomix context package, use these exclusion
parameters (offer the second variant when test projects should be omitted):

- Default: `*.md, *.git*, NullByte/*`
- Without test projects: `*.md, *.git*, NullByte/*, NullByte*Test*/**`

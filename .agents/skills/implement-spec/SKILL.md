---
name: implement-spec
description: "Implement the result of /to-spec and /to-tickets in code."
disable-model-invocation: true
---

You have been provided a spec. This spec should have tickets associated with it, describing how to implement the spec.
By default they are local files: `.scratch/<feature-slug>/spec.md` and `.scratch/<feature-slug>/issues/*.md`.

Use an issue tracker only when it is configured and available. Otherwise, use local tickets under `.scratch/` and
do not ask the user to configure a tracker unless they request remote publishing.

The goal is the entire spec implemented in the repository's current working tree, with every ticket resolved
according to the configured tracker or local-ticket workflow.

Follow the repository's `AGENTS.md`, user instructions, and Git safety rules before acting. In this TMS repository,
never run `git init`, `git commit`, or `git push`. Preserve the current branch and worktree; do not create branches,
worktrees, merge commits, or PRs unless the user explicitly requests and repository rules permit it. Ticket
completion is not permission to commit or publish changes.

The tickets are not a list of steps. They are a **task graph** with blocking relationships between them. This means there is always a **frontier** of tickets which are ready to be grabbed.

Do hands-on work directly by default. Delegate only when the task benefits from it and repository/user instructions
allow delegation.

Communication to and from subagents should be sparse. Communicate primarily through **context pointers**: to the spec, tickets, research notes, and the current diff. Don't duplicate information already available via pointers.

**Implementer subagents** run one at a time: they share the current worktree, so concurrent editors are not allowed.
Read-only exploration may run in parallel.

## Steps

1. Read the spec and tickets to understand the task graph.

2. (optional) Use an **exploration subagent** to conduct any exploration required by the tickets - relevant codebase files or external documentation. It saves its markdown notes under `.scratch/<feature-slug>/notes/` (git-ignored), where all later subagents can read them. This lets **implementer subagents** focus on implementation rather than exploration.

3. Keep work on the user's current branch and in the current worktree unless the user explicitly requests another workflow and repository rules allow it. Do not create a branch, worktree, merge, or PR by default.

4. Work on one ready ticket at a time. Use a fresh **implementer subagent** only when delegation is allowed and useful; do not run concurrent agents that edit the same worktree. In this repository the implementers are `backend-developer` (`src/**`) and `frontend-developer` (`frontend/src/**`); a ticket that spans both runs backend first, then frontend. Each implementer:
   - confirms it is working in the repository's current worktree and preserves existing user changes;
   - follows the `tdd` skill's test-first guidance when that skill is available in the active environment;
   - may hand test writing to the `tms-test-engineer` agent, which edits tests only;
   - meets the "Definition of done" in the root `AGENTS.md`: `dotnet build` (and `npm run build` when the frontend
     changed), targeted tests first, then `.\scripts\run-tests.ps1 -BackendOnly` or `-FrontendOnly`, plus updated docs;
   - reports the changes and validation performed without committing or merging.

5. Review the implementer's changes in the current worktree before starting the next ticket. Do not use a merger
   subagent or create a merge commit.

6. If this changes the **frontier** of available tickets, continue with the newly unblocked ticket after reviewing the current changes. Do not run concurrent edits in the shared worktree.

7. Once all tickets are complete, run `.\scripts\run-tests.ps1` and review the final diff with the `code-review`
   skill (fixed point `HEAD`, spec from step 1). Fix any issues in the current worktree; do not create a review
   branch or commit.

8. Update tracker tickets only if a tracker is configured and the user authorized those changes. For local tickets,
   set `**Status:**` to `done`. Do not open or modify a PR unless the user explicitly asks.

9. Leave the user's current worktree and unrelated changes intact.

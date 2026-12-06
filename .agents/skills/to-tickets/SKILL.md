---
name: to-tickets
description: Break a plan, spec, or conversation into tracer-bullet tickets with blocking edges, saved as local files or published to a configured tracker.
disable-model-invocation: true
---

# To Tickets

Break a plan, spec, or conversation into a set of **tickets**: tracer-bullet vertical slices, each declaring the tickets that **block** it.

Use the configured issue tracker when one is available. Otherwise, create local ticket files under
`.scratch/<feature-slug>/issues/`; do not ask the user to configure a tracker unless they request remote publishing.
Never invent tracker labels or configuration.

## Process

### 1. Gather context

Work from whatever is already in the conversation context. If the user passes a reference (a spec path, an issue number or URL) as an argument, fetch it and read its full body and comments. Without a reference, look for `.scratch/<feature-slug>/spec.md` from `/to-spec`.

### 2. Explore the codebase (optional)

If you have not already explored the codebase, do so to understand the current state of the code. Follow the root `AGENTS.md` and its context map. Ticket titles and descriptions use the vocabulary of `docs/domain/ubiquitous-language.md` and respect accepted ADRs in `docs/decisions/`.

Look for opportunities to prefactor the code to make the implementation easier. "Make the change easy, then make the easy change."

### 3. Draft vertical slices

Break the work into **tracer bullet** tickets.

<vertical-slice-rules>

- Each slice cuts a narrow but COMPLETE path through every layer it needs, vertical and NOT a horizontal slice of one layer. In this repository the layers are:
  - `Tms.Core`: entity lifecycle method, service, `BusinessRuleIds` exception;
  - `Tms.Infrastructure`: EF configuration and migration (see `src/Tms.Infrastructure/AGENTS.md`);
  - `Tms.Api`: controller and Problem Details mapping, plus a sample request in `Tms.Api.http`;
  - frontend: `core/models`, `core/api` service, feature screen;
  - tests: unit plus integration for every rule, and an Angular spec for UI behaviour;
  - docs: `docs/domain/business-rules.md` and any other affected docs.
- A completed slice is demoable or verifiable on its own
- Each slice is sized to fit in a single fresh context window
- Any prefactoring should be done first

</vertical-slice-rules>

Give each ticket its **blocking edges**: the other tickets that must complete before it can start. A ticket with no blockers can start immediately.

**Wide refactors are the exception to vertical slicing.** A **wide refactor** is one mechanical change (rename a column, retype a shared symbol) whose **blast radius** fans across the whole codebase, so a single edit breaks thousands of call sites at once and no vertical slice can land green. Don't force it into a tracer bullet; sequence it as **expand–contract**. First expand: add the new form beside the old so nothing breaks. Then migrate the call sites over in batches sized by blast radius (per package, per directory), each batch its own ticket blocked by the expand, keeping `dotnet build` and `.\scripts\run-tests.ps1` green batch to batch because the old form still exists (the repository has no CI). Finally contract: delete the old form once no caller remains, in a ticket blocked by every migrate batch. When even the batches can't stay green alone, keep the sequence in the current worktree (no extra branches) and add a final integrate-and-verify ticket blocked by all of them; green is promised only there.

### 4. Quiz the user

Present the proposed breakdown as a numbered list. For each ticket, show:

- **Title**: short descriptive name
- **Blocked by**: which other tickets (if any) must complete first
- **What it delivers**: the end-to-end behaviour this ticket makes work

Ask the user through the repository's `ask_user` tool; do not ask clarifying questions as plain-text output:

- Does the granularity feel right? (too coarse / too fine)
- Are the blocking edges correct: does each ticket only depend on tickets that genuinely gate it?
- Should any tickets be merged or split further?

Iterate until the user approves the breakdown.

### 5. Publish the tickets to the configured tracker

Publish the approved tickets. **How** depends on whether an issue tracker is configured (by default it is not, so use local files); the tickets are the same either way, only the shape of the blocking edges changes:

- **Local files** → write one file per ticket under `.scratch/<feature-slug>/issues/<NN>-<slug>.md`, numbered from `01` in dependency order (blockers first). Each file's "Blocked by" lists the numbers/titles it depends on. Use the per-ticket file template below: one ticket per file, never a single combined file.
- **A real issue tracker (GitHub, Linear, …)** → publish one issue per ticket in dependency order (blockers first) so each ticket's blocking edges can reference real identifiers. Use the platform's native blocking relationship where it has one; otherwise set each ticket's "Blocked by" to the blocking issues. If the source was an existing issue, make each ticket its sub-issue. Apply only labels the tracker already defines; never create labels.

Work the **frontier**: any ticket whose blockers are all done. For a purely linear chain that means top to bottom.

Do NOT close or modify any parent issue.

<local-ticket-template>

# <NN>: <Ticket title>

**What to build:** the end-to-end behaviour this ticket makes work, from the user's perspective, not a layer-by-layer implementation list.

**Blocked by:** the numbers/titles of the tickets that gate this one, or "None (can start immediately)".

**Status:** ready-for-agent

- [ ] Acceptance criterion 1
- [ ] Acceptance criterion 2

</local-ticket-template>

<issue-template>

## Parent (optional)

The parent issue's title followed by its reference on the tracker.

## What to build

The end-to-end behaviour this ticket makes work, from the user's perspective, not layer-by-layer implementation.

## Acceptance criteria

- [ ] Criterion 1
- [ ] Criterion 2

## Blocked by

- A reference to each blocking ticket, or "None (can start immediately)". Omit this section when blockers were set as native edges.

</issue-template>

In either form, acceptance criteria name the HTTP status and `ruleId` for every negative case, and include the tests and doc updates the slice needs. Avoid code snippets and file-level paths (folder or layer level is fine): they go stale fast. Exception: if a prototype produced a snippet that encodes a decision more precisely than prose can (state machine, reducer, schema, type shape), inline it and note briefly that it came from a prototype. Trim to the decision-rich parts, not a working demo, just the important bits.

---
name: to-spec
description: "Turn the current conversation into an implementation-ready TMS spec (business rules BR-001..BR-010, transport order lifecycle, Problem Details errors) and save it locally, or publish it to a configured tracker."
disable-model-invocation: true
---

Synthesize a spec from the current conversation and the codebase. Do NOT interview the user; use `ask_user` only to
confirm a decision that blocks the spec.

## Where the spec goes

- Default: `.scratch/<feature-slug>/spec.md` (git-ignored working area). Report that it was saved locally.
- Publish to an issue tracker only when one is configured and available and the user asked for it. Never invent
  tracker labels or configuration, and do not ask the user to set up a tracker.

## Process

1. **Gather context.** Follow the root `AGENTS.md` and the files its context map lists for the affected area. For
   lifecycle or business-rule changes read `docs/domain/business-rules.md` and `docs/domain/transport-lifecycle.md`.
   Use the vocabulary of `docs/domain/ubiquitous-language.md` and respect accepted ADRs in `docs/decisions/`.
   For a substantial domain change, delegate the draft to the read-only `tms-domain-analyst` agent and use its
   output as the spec body.

2. **Choose test seams.** Prefer existing seams, highest first:
   - HTTP integration tests (`WebApplicationFactory<Program>`) for API contracts, status codes and `ruleId`;
   - service unit tests on in-memory SQLite for business rules and lifecycle transitions;
   - an Angular spec next to the component or service for UI behaviour.

   Propose a new seam only when none of these can observe the behaviour. Confirm the seams with the user through
   `ask_user`.

3. **Write the spec** with the template below, sized to the feature. Do not pad sections or stories to reach a count.

## Template

The spec format for this repository is the "Output format" section of `.github/agents/tms-domain-analyst.agent.md`
(Summary through Assumptions). Use it unchanged and add two sections right after Summary:

- **Problem statement and user stories**: the user's problem, then `As a <actor>, I want <feature>, so that
  <benefit>` stories covering visible behaviour and important edge cases.
- **Out of scope**.

## Rules

- Every negative acceptance criterion names the HTTP status and the `ruleId`.
- File paths appear only in "Impacted files" and the test plan, at file or folder level. No code snippets, except a
  prototype snippet that states a decision more precisely than prose (state machine, type shape); trim it and note
  where it came from.
- Flag any contradiction with `docs/domain/business-rules.md` as an open question; never resolve it silently.
- A human approves the spec before `/to-tickets` or implementation starts.

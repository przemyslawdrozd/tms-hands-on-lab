# ADR-0005: Separate Greenfield and Legacy tracks on branches

- **Status:** Accepted (planned; branches not yet created)

## Context
The workshop has two tracks with different goals: designing and implementing new features (Greenfield) and
understanding and safely changing existing code (Legacy). Both should start from the same domain and code.

## Decision
Keep a single **shared core** (Phase 1) and derive two branches in later phases:
`lab/greenfield` (Phase 2 — architecture design, DDD, spec-driven development, agentic feature implementation) and
`lab/legacy` (Phase 3 — codebase discovery, reverse engineering, knowledge base, safe refactoring, bug fixing).
Phase 1 contains no track-specific content and no Copilot customization.

> **Note (2026-12):** Phase 4-style Copilot customization was added to the shared core ahead of the lab branches:
> `AGENTS.md` files, `.github/copilot-instructions.md`, `.github/instructions/`, `.github/agents/` and
> `.github/skills/`. The decision itself (shared core + `lab/greenfield` and `lab/legacy` branches) is unchanged.

## Consequences
- One domain, one vocabulary and one setup for all participants.
- Fixes to the shared core must be propagated to both branches.

## Alternatives
- Two separate repositories — duplicated setup and drift.
- One branch with both tracks mixed — conflicting goals and confusing for participants.

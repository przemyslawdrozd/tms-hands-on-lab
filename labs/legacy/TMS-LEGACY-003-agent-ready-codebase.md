# TMS-LEGACY-003 — Agent-Ready Codebase

## Context

You have completed the codebase discovery (TMS-LEGACY-001) and recreated the missing knowledge base under `docs/`
(TMS-LEGACY-002).
Before anyone changes the system, the team must decide how GitHub Copilot will use that knowledge in future sessions,
so that every agentic change follows the same safe workflow and loads only the context it needs.

The repository already contains a basic AI configuration. Treat it as the starting point and extend it; do not
replace or duplicate it:

| Existing artifact | Role today |
|---|---|
| `AGENTS.md` | Universal rules: commands, architecture invariants, safety, definition of done, context map |
| `.github/copilot-instructions.md` | Thin pointer to `AGENTS.md`, list of custom agents and skills |
| `frontend/AGENTS.md`, `src/Tms.Infrastructure/AGENTS.md`, `tests/AGENTS.md` | Area-specific rules, read on demand |
| `.github/instructions/*.instructions.md` | Path-scoped rules (`applyTo`) |
| `.github/agents/*.agent.md` | `orchestrator`, `tms-domain-analyst`, `tms-test-engineer`, `solution-architect` |
| `.github/skills/*/SKILL.md` | `tms-local-dev`, `architecture-visualization` |

## Task

Prepare this repository for safe and repeatable agentic software development.

Use the knowledge base generated during codebase discovery and reverse engineering.

Propose and create:

1. Concise repository-level Copilot instructions.
2. A documentation navigation strategy for selective context loading.
3. A custom agent responsible for legacy code analysis.
4. A reusable skill for change impact analysis.

The configuration must enforce the following workflow:

- Understand the relevant business context.
- Inspect existing implementation and dependencies.
- Identify potential regression risks.
- Plan changes before implementation.
- Preserve existing business behavior unless explicitly requested.
- Validate changes using automated tests.
- Update affected documentation when necessary.

Do not duplicate the entire knowledge base inside repository instructions.

Do not modify application source code.

Explain the purpose of each created artifact.

## Project-specific guidance

### 1. Repository-level instructions

- Update `AGENTS.md` (the single source of universal rules); keep `.github/copilot-instructions.md` a thin pointer.
- Add the mandatory workflow above as a short, ordered section, not as prose.
- Keep the existing safety rules intact: no `git commit` / `git push` / `git init`, no git history inspection, no
  reset of `src/Tms.Api/App_Data/tms-lab.db` without confirmation, CRLF line endings.
- Link to the knowledge base instead of copying business rules, schemas or lifecycle tables.

### 2. Documentation navigation strategy

- Give the knowledge base a single entry point (for example `docs/README.md`) that lists every document with a
  one-line purpose.
- Extend the **Context map** in `AGENTS.md` with "Read | When" rows that point to your recreated documents, e.g.:
  - transport order lifecycle and business rules → before changing services, entities or status transitions;
  - data model, migrations, indexes and SQLite triggers → before changing persistence;
  - API contract and Problem Details (`ruleId`, `errors`, `traceId`) → before changing controllers or DTOs;
  - frontend structure and DTO mirrors in `frontend/src/app/core/models` → before changing the UI.
- Consider path-scoped `.github/instructions/*.instructions.md` files (`applyTo`) for areas where rules must load
  automatically, such as `src/Tms.Core/Services/**` or `src/Tms.Infrastructure/Migrations/**`.
- Keep documents small and focused so an agent can load one topic without the rest.

### 3. Legacy code analysis agent

Create `.github/agents/legacy-code-analyst.agent.md` (or a similar name).

- Read-only: analyzes existing behavior, call paths (controller → service → `ITmsDbContext` → SQLite), data
  constraints and test coverage for a given area or symptom.
- Reports findings as **Fact** (with `path:line`), **Assumption** or **Open question**, consistent with TMS-LEGACY-001.
- Works on the current code only and respects the git history rule.
- Complements the existing agents: it does not write specifications (`tms-domain-analyst`), tests
  (`tms-test-engineer`) or architecture decisions (`solution-architect`). Decide whether `orchestrator` should
  delegate to it.

### 4. Change impact analysis skill

Create `.github/skills/change-impact-analysis/SKILL.md` (with optional `references/` or `assets/` files).

Given a proposed change, the skill should produce a repeatable report covering at least:

- affected business rules (`BusinessRuleIds`) and lifecycle transitions;
- affected layers and files across `Tms.Api`, `Tms.Core`, `Tms.Infrastructure` and `frontend`;
- persistence impact: entities, EF configuration, migrations, indexes, SQLite triggers, seed data;
- contract impact: endpoints, DTOs and their TypeScript mirrors, Problem Details `ruleId` values;
- multi-level protections that must be preserved (service checks, optimistic concurrency, database constraints);
- regression risks and the existing tests that cover them, plus missing tests;
- the validation commands to run (targeted `dotnet test --filter`, `npm run test:ci`, `dotnet build`);
- documentation that must be updated.

## Constraints

- Do not modify application source code, tests, migrations or the database.
- Changes are limited to AI configuration (`AGENTS.md` files, `.github/**`) and documentation (`docs/**`).
- Do not copy the knowledge base into instructions; reference it.
- Keep every instruction file concise; prefer links and checklists over long explanations.
- Work on the current state of the code only.

## Definition of Done

- Repository instructions describe the mandatory workflow and link to the knowledge base.
- A documentation navigation strategy exists: a knowledge base entry point and an updated context map.
- A legacy code analysis agent and a change impact analysis skill are created and listed in
  `.github/copilot-instructions.md`.
- Existing safety rules and agents remain intact and consistent with the new artifacts.
- A short explanation of the purpose of each created or changed artifact is provided.
- The configuration is verified in a fresh Copilot session, for example by asking for an impact analysis of a small,
  hypothetical change such as adding a new vehicle type.

## References

- [AGENTS.md](../../AGENTS.md) — current universal rules and context map
- [Copilot instructions](../../.github/copilot-instructions.md) — current agents and skills
- [TMS-LEGACY-002 — Reverse Engineering & Knowledge Base](TMS-LEGACY-002-reverse-engineering-knowledge-base.md)

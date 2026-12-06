---
name: change-impact-analysis
description: Impact analysis for TMS changes crossing layers, changing rules/lifecycle or API contracts, or touching persistence; map risks, protections, tests, and docs before implementation.
---

# Change impact analysis

Analyze a proposed change before implementation. Report only; do not edit files or implement the change.

## Workflow

1. **Scope** — Restate the requested behavior and identify unresolved decisions that affect its contract.
2. **Load context** — Use `docs/README.md` and the `AGENTS.md` Context map to open only relevant knowledge-base pages.
   Read the applicable nested `AGENTS.md` before planning changes in its area.
3. **Trace** — Check whether the proposed behavior already exists, then inspect its callers, DTOs/models, persistence
   mappings and relevant tests. If it already exists, state that and analyze only the requested delta. Cite findings
   with `path:line`; when behavior is absent, state the inspected scope.
4. **Map impact** — Account for each category below. Mark a category “none identified” only after checking it.
5. **Assess** — Record regression risks, protections to preserve, existing test coverage, missing tests, and decisions
   required before implementation.
6. **Report** — Produce the sections below. Keep confirmed facts, assumptions and open questions distinct.

## Impact checklist

- **Business rules and lifecycle:** affected `BusinessRuleIds`, implicit rules, status transitions, guards, rule-check
  order, and observable `HTTP status`, `ruleId`, validation `errors` and `traceId`.
- **Layers and files:** affected Angular components/API services, API controllers/configuration, Core services/entities,
  Infrastructure persistence, and direct callers/dependencies.
- **Persistence:** entity properties/relationships, EF configuration, migration requirements, indexes, SQLite triggers,
  concurrency tokens, UTC/decimal storage behavior, transactions and seed data.
- **Contracts:** endpoint methods/routes, C# DTOs and matching TypeScript models, JSON shape, enum values and
  Problem Details compatibility.
- **Protections:** applicable service checks, entity lifecycle methods, optimistic concurrency and database
  constraints/triggers; identify which existing layers must remain effective.
- **Regression risk and tests:** relevant unit, integration and frontend tests, uncovered acceptance cases, and the
  smallest exact commands to run.
- **Documentation:** knowledge-base pages, README or API examples that would become inaccurate.

## Report format

1. **Change and scope**
2. **Confirmed context** — facts with `path:line`
3. **Impact matrix** — category, affected behavior/files, evidence, and required action
4. **Protections and regression risks**
5. **Test plan** — test level, existing test or proposed case, and exact validation command
6. **Documentation updates**
7. **Assumptions and open decisions**

For backend tests, prefer one targeted command such as
`dotnet test tests/Tms.UnitTests/Tms.UnitTests.csproj --filter "FullyQualifiedName~<RelevantTestClass>"` and the
corresponding integration-test project when the HTTP contract or database behavior changes. Use filter syntax
supported by the test runner and shell; in PowerShell, keep selectors inside the quoted argument and do not
backslash-escape them. For frontend behavior, use
`cd frontend; npm run test:ci -- --include=<path-to-affected-spec>`. Include `dotnet build`; include
`cd frontend; npm run build` when frontend files or contracts change. Replace placeholders with test classes/specs
found in the repository and list only applicable commands.

## Completion

The report is complete when each checklist category is either evidenced as affected or explicitly checked with no
impact found; each current-behavior claim has a source reference; tests and documentation actions are named; and
unresolved decisions are visible before implementation.

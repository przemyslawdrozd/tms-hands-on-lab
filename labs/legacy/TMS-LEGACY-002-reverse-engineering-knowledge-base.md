# TMS-LEGACY-002 — Reverse Engineering & Knowledge Base

## Context

Discovery (TMS-LEGACY-001) gave you a general map of the system. The original documentation of the business
behavior is missing, so the team must now recreate it from the code, the database schema and the tests.

The resulting knowledge base is the input for the next tasks: it will be wired into the Copilot configuration
(TMS-LEGACY-003) and used when changing the system (TMS-LEGACY-004).

## Task

Based on the initial codebase discovery, perform reverse engineering of the core transport management workflows.

Focus on:

- Transport order lifecycle.
- Domain entities and relationships.
- State transitions and their constraints.
- Business rules and invariants.
- Cross-module dependencies.
- Data flows between frontend, backend and database.
- Domain events and integration mechanisms.
- Existing validation and error handling.
- Critical scenarios covered by automated tests.

For each business rule:

- Assign a unique identifier.
- Describe the observed behavior.
- Provide source code evidence.
- Identify relevant tests.
- Mark assumptions and unresolved questions.

Create a structured knowledge base under `docs/`.

Include architecture and workflow diagrams where useful.

Do not modify application source code or attempt to fix discovered defects.

Report suspected defects separately from confirmed business rules.

## Project-specific guidance

### Where to look

| Area | Starting points |
|---|---|
| Entities, lifecycle methods, enums | `src/Tms.Core/Models`, `src/Tms.Core/Enums` |
| Business services and validation | `src/Tms.Core/Services`, `src/Tms.Core/Exceptions` |
| Rule identifiers already used in code | `src/Tms.Core/BusinessRuleIds.cs` |
| HTTP API and error mapping | `src/Tms.Api/Controllers`, Problem Details setup in `src/Tms.Api` |
| Persistence | `src/Tms.Infrastructure/Persistence` (EF configurations, converters, trigger SQL), `src/Tms.Infrastructure/Migrations` |
| Seed data | `src/Tms.Infrastructure/Seed` |
| Frontend workflows | `frontend/src/app/features`, `frontend/src/app/core/api`, `frontend/src/app/core/models` |
| Tests | `tests/Tms.UnitTests`, `tests/Tms.IntegrationTests`, `frontend/src/**/*.spec.ts` |

### Business rules

- Where the code already defines a rule identifier (for example in `BusinessRuleIds`), reuse it. Give implicit rules
  that have no identifier in the code a new, clearly marked identifier.
- A rule may be enforced at several levels: frontend, service, entity lifecycle method, optimistic concurrency and
  database constraint or trigger. Record every level you find and the levels you expected but did not find.
- Describe the observable result of a violation: HTTP status, Problem Details `ruleId`, validation `errors`.
- Use this record for each rule:

  | Field | Content |
  |---|---|
  | ID | Existing or newly assigned identifier |
  | Rule | One-sentence statement |
  | Observed behavior | What the system actually does, including the error response |
  | Evidence | `path:line` for each enforcement level |
  | Tests | Tests that cover the rule, or "none found" |
  | Status | Confirmed / Assumption / Open question |

### Workflows and data flows

- Trace each workflow end-to-end: Angular component → `core/api` service → controller → business service →
  `ITmsDbContext` / EF Core → SQLite, and back to the UI.
- Cover at least: order creation, approval, vehicle assignment and reservation, shipment start, delivery,
  settlement, cancellation and the dashboard.
- If a mechanism from the focus list does not exist (for example domain events or external integrations), state that
  explicitly with evidence instead of leaving it out.

### Observing behavior

- You may build the solution, run the existing tests and run the application locally
  (`docs/getting-started.md`, sample requests in `src/Tms.Api/Tms.Api.http`) to confirm observed behavior.
- Requests that change data modify the local database. Restore it with `.\scripts\reset-database.ps1` only after
  confirming with your team.

### Suggested knowledge base structure

```text
docs/
  README.md                      # index: every document with a one-line purpose
  architecture/
    system-overview.md           # components, layers, dependencies, architecture diagram
    data-model.md                # entities, relationships, constraints, indexes, triggers, ER diagram
    api-overview.md              # endpoints, DTOs, Problem Details contract
  domain/
    ubiquitous-language.md       # domain terms
    transport-lifecycle.md       # states, transitions, guards, state diagram
    business-rules.md            # rule catalogue using the record above
    workflows.md                 # end-to-end flows, sequence diagrams
  analysis/
    test-coverage.md             # critical scenarios and the tests that cover them, gaps
    suspected-defects.md         # suspected defects, kept separate from the rules
    open-questions.md
```

Use Mermaid for diagrams (for example `stateDiagram-v2` for the lifecycle and `sequenceDiagram` for workflows). The
`architecture-visualization` skill can generate the component and data flow diagrams.

### Suspected defects

For each suspected defect record: identifier, affected rule or workflow, expected behavior, observed behavior,
evidence, reproduction steps, confidence level and missing tests. Do not fix it.

## Constraints

- Do not modify application source code, tests, migrations or configuration; changes are limited to `docs/`.
- Do not fix discovered defects; document them.
- Work on the current state of the code only.
- Every confirmed finding must reference the source (`path` or `path:line`).

## Definition of Done

- A structured knowledge base exists under `docs/` with an index.
- Every business rule has an identifier, observed behavior, source evidence, related tests and a status.
- The transport order lifecycle and the key workflows are documented, with diagrams where useful.
- Validation, error handling and test coverage of critical scenarios are documented, including gaps.
- Suspected defects and open questions are reported separately from confirmed business rules.

## References

- [TMS-LEGACY-001 — Codebase Discovery](TMS-LEGACY-001-codebase-discovery.md)
- [Getting started](../../docs/getting-started.md) — running the backend, frontend and tests locally

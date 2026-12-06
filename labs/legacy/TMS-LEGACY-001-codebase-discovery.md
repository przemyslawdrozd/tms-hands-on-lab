# TMS-LEGACY-001 — Codebase Discovery

## Context

You have inherited an existing legacy application with little or no documentation. Before changing anything, you
need to understand how the system works.

## Task

Perform a read-only discovery of this existing legacy application.

Analyze:

- Technology stack and application structure.
- Backend and frontend architecture.
- Application entry points.
- Modules and their responsibilities.
- Internal and external dependencies.
- Database schema and persistence mechanisms.
- Domain entities and their relationships.
- Critical business workflows.
- Existing tests and validation mechanisms.

For each important finding, provide source code references.

Distinguish confirmed facts from assumptions and open questions.

Do not modify application source code.

Provide a concise system overview and recommend areas that require deeper reverse engineering.

## Constraints

- Read-only: do not modify application source code, tests, configuration or the database.
- Work on the current state of the code only.
- Every important finding must reference the source (`path` or `path:line`).

## Definition of Done

- A concise system overview covering every area listed above.
- Findings labelled as **Fact** (with a source reference), **Assumption** or **Open question**.
- A prioritized list of areas recommended for deeper reverse engineering, with a short justification for each.

## References

- [Getting started](../../docs/getting-started.md) — running the backend, frontend and tests locally

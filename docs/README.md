# Documentation index

## Getting started and development

- [Getting started](getting-started.md) — local setup, application startup, health checks, database initialization, and tests.
- [Environment setup](development/environment-setup.md) — prerequisites and development environment preparation.
- [Technology versions](development/technology-versions.md) — supported .NET, Node.js, npm, and framework versions.

## Architecture

- [System overview](architecture/system-overview.md) — current backend components, project dependencies, request flow, startup, and error handling.
- [Data model](architecture/data-model.md) — SQLite tables, relationships, indexes, constraints, triggers, and schema discrepancies.
- [API overview](architecture/api-overview.md) — HTTP endpoints, DTOs, error contract, and persistence boundary.

## Domain

- [Ubiquitous language](domain/ubiquitous-language.md) — implemented TMS terms and their source references.
- [Transport-order lifecycle](domain/transport-lifecycle.md) — order states, transitions, coordinated records, and HTTP outcomes.
- [Business rules](domain/business-rules.md) — rule catalogue with enforcement levels, responses, tests, and evidence.
- [Workflows](domain/workflows.md) — end-to-end UI-to-database traces for core operations.

## Analysis

- [Test coverage](analysis/test-coverage.md) — critical-scenario test map, existing coverage, and gaps.
- [Suspected defects](analysis/suspected-defects.md) — evidence-backed potential defects, separate from confirmed behavior.
- [Open questions](analysis/open-questions.md) — unresolved domain and API-contract decisions.

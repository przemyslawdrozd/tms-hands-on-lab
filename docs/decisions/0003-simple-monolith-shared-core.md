# ADR-0003: Simple monolith as the shared core

- **Status:** Accepted (Phase 1)

## Context
Phase 1 produces a neutral baseline from which both the Greenfield and Legacy labs will branch. It must be easy to
understand, run locally and change, without prescribing the architecture participants will design later.

## Decision
Build a **simple layered monolith**: `Tms.Api` (controllers, ProblemDetails middleware, OpenAPI, health, DI) →
`Tms.Infrastructure` (EF Core `TmsDbContext`, configurations, migrations, seeder) → `Tms.Core` (entities, enums,
DTOs, exceptions, business services, `ITmsDbContext`); plus an Angular SPA and a SQLite file. One process, one
database, `localhost` only, no authentication.

## Consequences
- Low cognitive load; fast setup; easy to debug.
- Business logic lives in services and entity lifecycle methods, not in a rich DDD model — intentionally leaving room
  for later phases.
- Not a reference architecture for production systems.

## Alternatives
- Modular monolith or microservices — out of scope; would bias the Greenfield lab.
- Clean/Onion architecture with many projects — more ceremony than the baseline needs.

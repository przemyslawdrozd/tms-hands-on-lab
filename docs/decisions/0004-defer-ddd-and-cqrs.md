# ADR-0004: Defer DDD, CQRS and messaging patterns

- **Status:** Accepted (Phase 1)

## Context
Architecture design, DDD and spec-driven development are the subject of the Greenfield lab (Phase 2). Implementing
them in the shared core would pre-empt those exercises and complicate the Legacy lab baseline.

## Decision
Phase 1 does **not** use full DDD tactical patterns, CQRS, MediatR, event sourcing, domain events, event bus,
outbox/inbox or microservices. Entities carry simple lifecycle methods (e.g. `Approve()`, `Cancel(reason)`) that
guard status transitions; orchestration lives in plain application services.

## Consequences
- Simple, readable code for participants of all levels.
- Some logic is spread between entities and services — an intentional starting point for later refactoring/design exercises.

## Alternatives
- Full DDD aggregates with domain events — premature for the baseline.
- CQRS with MediatR — adds indirection without benefit at this size.

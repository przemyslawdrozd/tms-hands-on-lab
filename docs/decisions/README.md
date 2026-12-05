# Architecture Decision Records

Short ADRs for Phase 1 (Shared Core). Format: Status · Context · Decision · Consequences · Alternatives.
Source of truth: [`docs/planning/phase-01-implementation-plan.md`](../planning/phase-01-implementation-plan.md).

| ADR | Title | Status |
|---|---|---|
| [0001](0001-use-sqlite.md) | Use SQLite as the database | Accepted |
| [0002](0002-use-angular-frontend.md) | Use Angular for the frontend | Accepted |
| [0003](0003-simple-monolith-shared-core.md) | Simple monolith as the shared core | Accepted |
| [0004](0004-defer-ddd-and-cqrs.md) | Defer DDD, CQRS and messaging patterns | Accepted |
| [0005](0005-separate-greenfield-and-legacy-tracks.md) | Separate Greenfield and Legacy tracks on branches | Accepted (planned) |
| [0006](0006-ef-dbcontext-without-repositories.md) | Use EF Core DbContext directly, without repositories | Accepted |
| [0007](0007-reservation-concurrency-strategy.md) | Vehicle reservation concurrency strategy (BR-003) | Accepted |

New ADRs: copy an existing file, use the next number, keep it short.

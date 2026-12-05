# ADR-0006: Use EF Core DbContext directly, without repositories

- **Status:** Accepted (Phase 1)

## Context
EF Core's `DbContext`/`DbSet` already implement Unit of Work and Repository patterns. A generic repository on top
would be an empty abstraction, yet services in `Tms.Core` must not depend on `Tms.Infrastructure`.

## Decision
Define `ITmsDbContext` in `Tms.Core` (DbSets, `SaveChangesAsync` and a transaction helper), implemented by
`TmsDbContext` in `Tms.Infrastructure`. Services use it directly. There is no `Repositories/` folder.
`Tms.Core` therefore references `Microsoft.EntityFrameworkCore` (abstractions only, no provider).

## Consequences
- Less code; full LINQ and EF features (transactions, concurrency tokens) available in services.
- `Tms.Core` is coupled to EF Core abstractions (accepted trade-off).
- Unit tests use a real SQLite in-memory connection instead of mocking repositories.

## Alternatives
- Generic `IRepository<T>` — duplicates EF Core, hides useful features.
- Specific repositories per aggregate — more appropriate once a DDD model exists (possible Greenfield topic).

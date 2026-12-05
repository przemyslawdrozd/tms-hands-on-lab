# ADR-0001: Use SQLite as the database

- **Status:** Accepted (Phase 1)

## Context
Workshop participants run the app on their own Windows laptops. Setup must be fast and reliable, with no server
installation, licences or Docker. Data is synthetic and the app runs on `localhost` only.

## Decision
Use **SQLite** via EF Core (`Microsoft.EntityFrameworkCore.Sqlite`). The database file is
`src/Tms.Api/App_Data/tms-lab.db` (connection string `ConnectionStrings:Tms` = `Data Source=App_Data/tms-lab.db`,
git-ignored). Schema is managed by EF Core migrations (`InitialCreate`); deterministic seed data is applied on startup
or via `--init-db`. Tests use SQLite in-memory connections (unit) and isolated temp files (integration).

## Consequences
- Zero-install database; reset = delete the file and re-run `--init-db` (`scripts/reset-database.ps1`).
- SQLite limitations must be handled: EF Core cannot `SUM`/`ORDER BY` `decimal` server-side (aggregate in memory);
  enums are stored as strings; limited concurrency (single writer).
- DB-level rules use SQLite features (unique indexes, plus `BEFORE INSERT`/`BEFORE UPDATE` triggers for BR-003).

## Alternatives
- SQL Server / LocalDB — heavier install, Windows-specific.
- PostgreSQL in Docker — Docker is out of scope for Phase 1.
- EF Core InMemory provider — not relational; no constraints, triggers or transactions.

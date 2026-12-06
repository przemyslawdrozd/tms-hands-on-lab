Also follow the root AGENTS.md.
# Tms.Infrastructure (persistence layer)

## Context and entity configuration
- `TmsDbContext` (`Persistence/TmsDbContext.cs`) implements `ITmsDbContext` from `Tms.Core`; `Tms.Core` must never
  reference this project.
- Configurations live in `Persistence/Configurations/*Configuration.cs` and are loaded by `ApplyConfigurationsFromAssembly`.
  Add every new property there; do not rely on conventions.
- Decimals need `HasPrecision(...)` (18,2 for amounts/weights, 18,4 for per-km rates). SQLite stores them as TEXT, so
  server-side `SUM`/`ORDER BY`/comparisons on decimals are wrong or unsupported: aggregate and compare in memory.
- Enums use `HasConversion<string>().HasMaxLength(...)`. `DateTime`/`DateTime?` get UTC converters via
  `ConfigureConventions` (`UtcDateTimeConverter.cs`); do not add per-property date conversions.

## BR-003 triggers and concurrency
- The two overlap triggers are defined in `Persistence/ReservationOverlapTriggerSql.cs` and created/dropped in
  `Migrations/20261204135125_InitialCreate.cs` (Up lines 289-290, Down lines 296-297).
- Any migration that rebuilds, renames or alters `VehicleReservations` (EF's SQLite table rebuild drops triggers) must
  drop and re-create both triggers with `migrationBuilder.Sql(ReservationOverlapTriggerSql.*)`. Triggers compare
  `Status`, `StartsAt`, `EndsAt` as TEXT, so keep those column formats unchanged.
- `Vehicle.Version` is the concurrency token (`VehicleConfiguration`); keep it as `IsConcurrencyToken()`.
- `Tms.Core/Services/PersistenceGuard.cs` translates DB errors by message text: any message containing `BR-003`
  (`ReservationOverlapTriggerSql.ErrorMessage`) and `UNIQUE constraint failed: Settlements.TransportOrderId` (BR-007).
  Renaming the trigger message, the `Settlements.TransportOrderId` unique index/column, or the table breaks this
  translation; update `PersistenceGuard` and its tests together with any such change.

## Migrations
- Local tool: `dotnet-ef` 10.0.15 in `.config/dotnet-tools.json`; run `dotnet tool restore` first.
- `Microsoft.EntityFrameworkCore.Design` is referenced only by `Tms.Api`, and `TmsDbContextDesignTimeFactory`
  (SQLite `design-time.db`, found in this project's assembly) supplies the context, so use:
  `dotnet ef migrations add <Name> --project src/Tms.Infrastructure --startup-project src/Tms.Api` (unverified:
  not executed here; it creates files, so run it only when a schema change is requested).
- Never edit an applied migration or `Migrations/TmsDbContextModelSnapshot.cs` by hand; add a new migration.

## Seed and initialization
- Seed JSON is `database/seed-data/*.json`, embedded by the csproj as `Tms.Infrastructure.SeedData.<file>`;
  a new file also needs a model in `Seed/SeedModels.cs` and loading in `TmsDataSeeder`.
- `TmsDataSeeder` is idempotent (skips if any vehicle or transport order exists), one transaction; keep fixed ids/UTC dates.
- `DatabaseInitializer` migrates, then seeds. Tms.Api runs it at startup if `Database:InitializeOnStartup` is true
  (seeding only if `Database:Seed` is true); `dotnet run --project src/Tms.Api -- --init-db` does it and exits.

## Safety and verification
- Never read, modify or delete `src/Tms.Api/App_Data/tms-lab.db`. Resetting it (`scripts/reset-database.ps1`)
  requires explicit user confirmation.
- After any schema, configuration, trigger or seed change run `dotnet test tests/Tms.UnitTests/Tms.UnitTests.csproj`
  (in-memory SQLite with migrations and triggers). `dotnet build` is a safe check.

# ADR-0007: Vehicle reservation concurrency strategy (BR-003)

- **Status:** Accepted (Phase 1)

## Context
BR-003 forbids overlapping `Active` reservations of a vehicle (half-open intervals `[start, end)`). A check-then-insert
in application code alone is vulnerable to races when two dispatchers assign the same vehicle concurrently.

## Decision
Defence in depth:
1. **Service check** for overlapping active reservations inside a database transaction.
2. **Optimistic concurrency** — `Vehicle.Version` (int) is an EF Core concurrency token. `Vehicle.Touch()`
   increments it on every modification of the vehicle: assignment, shipment start, delivery, cancellation and
   manual update. A concurrent assignment of the same vehicle fails with `DbUpdateConcurrencyException`, which is
   mapped to **409 `BR-003`** (title "Concurrency conflict.").
3. **Database guarantee** — two SQLite triggers on `VehicleReservations`, defined in the `InitialCreate` migration
   via `ReservationOverlapTriggerSql`:
   - `TR_VehicleReservations_PreventOverlap_Insert` (`BEFORE INSERT`)
   - `TR_VehicleReservations_PreventOverlap_Update` (`BEFORE UPDATE OF Status, StartsAt, EndsAt, VehicleId`)

   Both run `RAISE(ABORT, 'BR-003: …')` when an `Active` reservation would overlap another active reservation of
   the same vehicle. `PersistenceGuard` and `TmsExceptionHandler` translate the resulting `DbUpdateException` into
   **409 `BR-003`**.

## Consequences
- Double booking is prevented even under concurrent requests or direct DB writes.
- The losing request receives 409 and may retry.
- The trigger is raw SQL in a migration (SQLite-specific), must be kept in sync with the overlap definition.

## Alternatives
- Pessimistic locking (`SELECT … FOR UPDATE`) — not supported by SQLite.
- Serializable transactions only — SQLite's single-writer model helps, but gives no explicit conflict signal for the API.
- Application-level lock (in-process mutex) — breaks with multiple processes and is invisible to the database.

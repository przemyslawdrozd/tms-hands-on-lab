# Data Model — Phase 1 Shared Core

> This document is derived from `src/Tms.Infrastructure/Persistence` (configurations and the `InitialCreate` migration)
> and `src/Tms.Core/Models`. See also [system overview](system-overview.md) and [API overview](api-overview.md).

- **Database:** SQLite, in the file `src/Tms.Api/App_Data/tms-lab.db`. It is created automatically and is
  git-ignored (`*.db`).
- **Migrations:** `20261204135125_InitialCreate` and `20261206134326_CreateDelayAlerts` (EF Core 10.0.15).
- **Design-time factory:** `TmsDbContextDesignTimeFactory` uses `design-time.db`. It exists only for `dotnet ef`
  commands.

## 1. Entity-relationship diagram

```mermaid
erDiagram
    Vehicles ||--o{ TransportOrders : "assigned to (AssignedVehicleId, nullable)"
    Vehicles ||--o{ VehicleReservations : "reserved by"
    TransportOrders ||--o{ VehicleReservations : "creates"
    TransportOrders ||--o| Shipments : "executed as (unique TransportOrderId)"
    Vehicles ||--o{ Shipments : "carries"
    Shipments ||--o{ TrackingEvents : "has (cascade delete)"
    TransportOrders ||--o{ DelayAlerts : "has (one Open per order)"
    Shipments ||--o{ DelayAlerts : "has"
    TrackingEvents ||--o| DelayAlerts : "source event (unique)"
    TransportOrders ||--o| Settlements : "settled by (unique TransportOrderId, BR-007)"
    Settlements ||--o{ AdditionalCharges : "has (cascade delete)"
    FreightRates }o..o{ Vehicles : "rate per VehicleType (no FK)"

    Vehicles {
        int Id PK
        string RegistrationNumber UK "max 20, upper-case"
        string Manufacturer "max 100"
        string Model "max 100"
        string VehicleType "enum as TEXT"
        decimal MaxCapacityKg "TEXT (18,2)"
        string Status "enum as TEXT"
        int Version "concurrency token"
        datetime CreatedAt "UTC"
        datetime UpdatedAt "UTC"
    }
    TransportOrders {
        int Id PK
        string OrderNumber UK "TO-yyyy-nnnn, max 20"
        string CustomerName "max 200"
        string Origin "max 200"
        string Destination "max 200"
        string CargoDescription "max 500"
        decimal CargoWeightKg "TEXT (18,2)"
        decimal DistanceKm "TEXT (18,2)"
        datetime PlannedPickupDate "UTC"
        datetime PlannedDeliveryDate "UTC"
        int AssignedVehicleId FK "nullable"
        string Status "enum as TEXT"
        string CancellationReason "nullable, max 500"
        datetime CreatedAt "UTC"
        datetime UpdatedAt "UTC"
    }
    VehicleReservations {
        int Id PK
        int VehicleId FK
        int TransportOrderId FK
        datetime StartsAt "inclusive"
        datetime EndsAt "exclusive"
        string Status "Active | Completed | Released"
        datetime CreatedAt "UTC"
        datetime ReleasedAt "nullable"
    }
    Shipments {
        int Id PK
        int TransportOrderId FK "unique"
        int VehicleId FK
        string Status "InTransit | Delivered"
        datetime StartedAt "UTC"
        datetime DeliveredAt "nullable"
    }
    TrackingEvents {
        int Id PK
        int ShipmentId FK
        string EventType "enum as TEXT, max 30"
        string Location "max 200"
        string Description "max 1000"
        datetime Timestamp "UTC"
    }
    DelayAlerts {
        int Id PK
        int TransportOrderId FK
        int ShipmentId FK
        int SourceEventId FK "unique"
        string Description "max 1000"
        datetime Date "UTC, source event timestamp"
        string Status "Open | Resolved"
    }
    Settlements {
        int Id PK
        int TransportOrderId FK "unique"
        decimal DistanceKm "TEXT (18,2)"
        decimal RatePerKm "TEXT (18,4)"
        decimal BaseCost "TEXT (18,2)"
        decimal AdditionalChargesTotal "TEXT (18,2)"
        decimal TotalCost "TEXT (18,2)"
        string Currency "PLN, max 3"
        datetime CreatedAt "UTC"
    }
    AdditionalCharges {
        int Id PK
        int SettlementId FK
        string Description "max 200"
        decimal Amount "TEXT (18,2)"
    }
    FreightRates {
        int Id PK
        string VehicleType UK "enum as TEXT"
        decimal RatePerKm "TEXT (18,4)"
        string Currency "PLN, max 3"
    }
```

Every primary key is an `INTEGER` with autoincrement. Every string column is `NOT NULL`, except
`CancellationReason`, `ReleasedAt` and `DeliveredAt`, which are nullable.

## 2. Constraints

| Table | Constraint | Type | Purpose / behaviour |
|---|---|---|---|
| TransportOrders | `IX_TransportOrders_OrderNumber` | Unique index | Order numbers are unique |
| TransportOrders | `IX_TransportOrders_Status`, `IX_TransportOrders_AssignedVehicleId` | Index | Filtering |
| TransportOrders | `AssignedVehicleId → Vehicles.Id` | FK, **Restrict**, nullable | Assigned vehicle. The value is kept after cancellation. |
| Vehicles | `IX_Vehicles_RegistrationNumber` | Unique index | Registrations are unique. The API rejects duplicates with **400** before saving. |
| Vehicles | `IX_Vehicles_Status` | Index | Filtering |
| Vehicles | `Version` | Concurrency token | Optimistic concurrency (BR-003). Incremented on every vehicle change. |
| VehicleReservations | `VehicleId → Vehicles.Id` | FK, **Restrict** | |
| VehicleReservations | `TransportOrderId → TransportOrders.Id` | FK, **Restrict** | |
| VehicleReservations | `IX_VehicleReservations_VehicleId_Status`, `IX_VehicleReservations_TransportOrderId` | Index | Overlap checks and history |
| VehicleReservations | `TR_VehicleReservations_PreventOverlap_Insert` | Trigger, `BEFORE INSERT` | BR-003: `RAISE(ABORT, 'BR-003: …')` when a new `Active` row overlaps another `Active` row of the same vehicle |
| VehicleReservations | `TR_VehicleReservations_PreventOverlap_Update` | Trigger, `BEFORE UPDATE OF Status, StartsAt, EndsAt, VehicleId` | Same check on update, excluding the row itself |
| Shipments | `IX_Shipments_TransportOrderId` | Unique index | At most one shipment per order |
| Shipments | `TransportOrderId → TransportOrders.Id`, `VehicleId → Vehicles.Id` | FK, **Restrict** | |
| Shipments | `IX_Shipments_Status`, `IX_Shipments_VehicleId` | Index | |
| TrackingEvents | `ShipmentId → Shipments.Id` | FK, **Cascade** | |
| TrackingEvents | `IX_TrackingEvents_ShipmentId_Timestamp` | Index | Chronological history |
| DelayAlerts | `TransportOrderId`, `ShipmentId`, `SourceEventId` | FKs, **Restrict** | Links the alert to the order, shipment and source tracking event |
| DelayAlerts | `IX_DelayAlerts_SourceEventId` | Unique index | A tracking event can be the source of at most one alert |
| DelayAlerts | `IX_DelayAlerts_TransportOrderId` | Filtered unique index (`Status = 'Open'`) | BR-011: at most one open alert per transport order; resolved alerts do not block later alerts |
| Settlements | `IX_Settlements_TransportOrderId` | Unique index | **BR-007**: at most one settlement per order. A violation is mapped to 409 BR-007. |
| Settlements | `TransportOrderId → TransportOrders.Id` | FK, **Restrict** | |
| AdditionalCharges | `SettlementId → Settlements.Id` | FK, **Cascade** | |
| AdditionalCharges | `IX_AdditionalCharges_SettlementId` | Index | |
| FreightRates | `IX_FreightRates_VehicleType` | Unique index | One rate per vehicle type |

**What is enforced where:**

- **CHECK constraints:** there are none. Positive values (BR-009), date order (BR-008), max lengths and status
  rules are enforced in the services and entities.
- **Max lengths:** these are also declared as `maxLength` in the schema. SQLite does not enforce them.
- **Overlap triggers:** both triggers treat intervals as half-open `[StartsAt, EndsAt)`. They compare the ISO-like
  `TEXT` timestamps as strings.

## 3. Enum storage

All enums are stored as `TEXT`, using `HasConversion<string>()` with max length 20; `EventType` has max length 30.
The JSON API uses the same names.

| Enum | Values |
|---|---|
| `TransportOrderStatus` | `Draft`, `Approved`, `Assigned`, `InTransit`, `Delivered`, `Settled`, `Cancelled` |
| `VehicleStatus` | `Available`, `Reserved`, `InTransit`, `Maintenance`, `OutOfService` |
| `VehicleType` | `Van`, `LightTruck`, `HeavyTruck`, `Refrigerated` |
| `ReservationStatus` | `Active`, `Completed`, `Released` |
| `ShipmentStatus` | `InTransit`, `Delivered` |
| `TrackingEventType` | `ShipmentStarted`, `VehicleDeparted`, `LocationUpdated`, `ShipmentDelayed`, `ShipmentDelivered` |
| `DelayAlertStatus` | `Open`, `Resolved` (`Open` is changed to `Resolved` when the associated shipment is delivered) |

## 4. Decimal and date/time storage

- **Decimals.** The SQLite provider stores `decimal` as `TEXT`, which preserves exact values.
  - Precision is configured as `(18,2)`, except `RatePerKm`, which uses `(18,4)`.
  - The SQLite provider cannot translate `SUM` or `<`/`>` on decimals. Wherever decimals must be aggregated or
    compared, the code does it **in memory** after loading rows:
    - the dashboard's `totalTransportCosts`
    - the capacity filter of the available-vehicles search
  - Money values are rounded with `Math.Round(x, 2, MidpointRounding.AwayFromZero)`.
- **Dates.** Every `DateTime` is UTC.
  - Values are stored as ISO-8601-like `TEXT`. `UtcDateTimeConverter` and the nullable variant set
    `DateTimeKind.Utc` when values are read.
  - Incoming API dates are normalised to UTC: `Unspecified` is treated as UTC, and `Local` is converted.
  - Planned pickup and delivery are full timestamps, not dates.

## 5. Seeding

**Source.** The seed data lives in `database/seed-data/*.json`:

- `freight-rates.json`
- `vehicles.json`
- `transport-orders.json`
- `vehicle-reservations.json`
- `shipments.json`
- `tracking-events.json`
- `settlements.json`

These files are embedded in `Tms.Infrastructure` as resources named `Tms.Infrastructure.SeedData.<file>`, so seeding
does not depend on the working directory.

**Mechanism.** The seeder is `Tms.Infrastructure.Seed.TmsDataSeeder`.

- **When it runs:**
  - on API start-up, when `Database:InitializeOnStartup=true` and `Database:Seed=true` (the defaults);
  - with `dotnet run --project src/Tms.Api -- --init-db`, which migrates, seeds and exits.
- **Idempotent.** The seeder is skipped when **any** vehicle or transport order already exists. Freight rates are
  inserted only if the table is empty.
- **Atomic.** It runs in a single transaction and uses the **fixed ids** from the JSON files, so seeded entities
  have predictable ids.
- **Consistent values.** Vehicles start with `Version = 1`. Settlement totals are computed with the same rounding
  as `SettlementService`.
- **Reset.** `scripts/reset-database.ps1` deletes only `tms-lab.db`, `tms-lab.db-wal`, `tms-lab.db-shm` and
  `tms-lab.db-journal`, then runs `--init-db`.

### Seed content (synthetic data)

| Data set | Count | Breakdown |
|---|---:|---|
| Freight rates | 4 | Van 3.20 · LightTruck 4.10 · HeavyTruck 5.60 · Refrigerated 6.40 PLN/km |
| Vehicles | 12 | **Status:** Available 3 · Reserved 2 · InTransit 5 · Maintenance 1 · OutOfService 1. **Type:** HeavyTruck 5 · Van 3 · LightTruck 2 · Refrigerated 2 |
| Transport orders | 20 | `TO-2026-0001` … `TO-2026-0020`: Draft 3 · Approved 3 · Assigned 2 · InTransit 5 · Delivered 2 · Settled 3 · Cancelled 2 |
| Vehicle reservations | 13 | Active 7 · Completed 5 · Released 1 |
| Shipments | 10 | InTransit 5 · Delivered 5 |
| Tracking events | 32 | ShipmentStarted 10 · VehicleDeparted 10 · LocationUpdated 5 · ShipmentDelayed 2 · ShipmentDelivered 5 |
| Settlements | 3 | Orders 1–3, with 4 additional charges in total. Grand total **4 089.50 PLN** |

**Seed details that matter for workshop scenarios:**

- **Orders by id:**
  - Settled: 1–3
  - Delivered: 4–5
  - Cancelled: 6 (no vehicle) and 7 (vehicle 3, which stays recorded)
  - InTransit: 8–12
  - Assigned: 13–14
  - Approved: 15–17 (order 17 weighs 18 000 kg)
  - Draft: 18–20
- **Available vehicles:**
  - 1 (Van, 1 200 kg, `WE 101TA`)
  - 2 (HeavyTruck, 24 000 kg)
  - 3 (LightTruck, 6 000 kg, `PO 203KC`)
- **Other vehicles:**
  - Vehicle 11 (`WE 911TL`, Van) is in `Maintenance`, and vehicle 12 is `OutOfService`. Both are useful for BR-010.
  - Vehicles 9 and 10 are `Reserved`.
- **Settlements:**
  - Order 1: 345 km × 5.60 = 1 932.00, plus 150.00 in charges = **2 082.00 PLN**.
  - Order 2: 300 km × 4.10 = 1 230.00, plus 205.50 = **1 435.50 PLN**.
  - Order 3: 80 km × 6.40 = 512.00, plus 60.00 = **572.00 PLN**.
- **Customers** (fictitious): Northwind Traders Polska, Contoso Retail, Wingtip Fresh Foods, Fabrikam Industrial,
  Tailspin Furniture.
- **Cities:** Wrocław, Warszawa, Poznań, Kraków, Gdańsk, Łódź, Katowice.
- **Ids of new records.** On a freshly seeded database, the next created order gets id 21 (`TO-<current year>-…`)
  and the next shipment gets id 11. See `src/Tms.Api/Tms.Api.http`.

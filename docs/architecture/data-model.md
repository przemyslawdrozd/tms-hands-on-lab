# TMS persistence data model

| Field | Value |
|---|---|
| View | AS-IS |
| Generated | 2026-12-06 |
| Evidence baseline | Current checked-out EF Core configuration and migration source; no history inspected |
| Store | SQLite, configured by the API as `App_Data/tms-lab.db` |

This page describes the schema represented by the current EF Core entity configurations and initial migration. The
database file itself was not read. The initial migration is the source for the schema it creates; model-configuration
and migration differences are called out rather than silently reconciled.

## Entity and relationship diagram

```mermaid
flowchart LR
    orders["<b>TransportOrders</b><br/>[SQLite table]<br/>Order and lifecycle state"]
    vehicles["<b>Vehicles</b><br/>[SQLite table]<br/>Fleet and concurrency version"]
    reservations["<b>VehicleReservations</b><br/>[SQLite table]<br/>Vehicle/order time windows"]
    shipments["<b>Shipments</b><br/>[SQLite table]<br/>Execution and delivery"]
    events["<b>TrackingEvents</b><br/>[SQLite table]<br/>Shipment event history"]
    settlements["<b>Settlements</b><br/>[SQLite table]<br/>Order cost calculation"]
    charges["<b>AdditionalCharges</b><br/>[SQLite table]<br/>Settlement line items"]
    rates["<b>FreightRates</b><br/>[SQLite table]<br/>Per-vehicle-type rates"]

    orders -- "AssignedVehicleId; nullable FK; RESTRICT" --> vehicles
    reservations -- "VehicleId FK; RESTRICT" --> vehicles
    reservations -- "TransportOrderId FK; RESTRICT" --> orders
    shipments -- "TransportOrderId FK; unique in migration; RESTRICT" --> orders
    shipments -- "VehicleId FK; RESTRICT" --> vehicles
    events -- "ShipmentId FK; CASCADE" --> shipments
    settlements -- "TransportOrderId FK; model unique, migration not unique; RESTRICT" --> orders
    charges -- "SettlementId FK; CASCADE" --> settlements

    classDef table fill:#85bbf0,stroke:#5d82a8,color:#000
    class orders,vehicles,reservations,shipments,events,settlements,charges,rates table
```

**Legend:** Each arrow starts at the table containing the foreign key and points to its referenced table. `RESTRICT`
and `CASCADE` identify the configured delete behavior. The settlement uniqueness label flags a difference between the
EF model and the initial migration; see below.

## Tables and columns

Column names below follow the initial migration. Enum representation, decimal precision, and configuration-level
uniqueness are cross-checked against the entity configuration classes.

| Table | Columns and storage-relevant properties | Evidence |
|---|---|---|
| `TransportOrders` | `Id` PK; `OrderNumber` string max 20; `CustomerName`, `Origin`, `Destination` max 200; `CargoDescription` max 500; `CargoWeightKg`, `DistanceKm` decimal(18,2); `PlannedPickupDate`, `PlannedDeliveryDate`; nullable `AssignedVehicleId`; `Status` string enum max 20; nullable `CancellationReason` max 500; `CreatedAt`, `UpdatedAt`. | `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:51-81`, `src/Tms.Infrastructure/Persistence/Configurations/TransportOrderConfiguration.cs:11-30` |
| `Vehicles` | `Id` PK; `RegistrationNumber` max 20; `Manufacturer`, `Model` max 100; `VehicleType` string enum max 20; `MaxCapacityKg` decimal(18,2); `Status` string enum max 20; integer `Version`; `CreatedAt`, `UpdatedAt`. | `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:30-49`, `src/Tms.Infrastructure/Persistence/Configurations/VehicleConfiguration.cs:11-25` |
| `VehicleReservations` | `Id` PK; required `VehicleId`, `TransportOrderId`; `StartsAt`, `EndsAt`; `Status` string enum max 20; `CreatedAt`; nullable `ReleasedAt`. | `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:138-166`, `src/Tms.Infrastructure/Persistence/Configurations/VehicleReservationConfiguration.cs:12-34` |
| `Shipments` | `Id` PK; required `TransportOrderId`, `VehicleId`; `Status` string enum max 20; `StartedAt`; nullable `DeliveredAt`. | `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:109-136`, `src/Tms.Infrastructure/Persistence/Configurations/ShipmentConfiguration.cs:9-26` |
| `TrackingEvents` | `Id` PK; required `ShipmentId`; `EventType` string enum max 30; `Location` max 200; `Description` max 1000; `Timestamp`. | `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:190-210`, `src/Tms.Infrastructure/Persistence/Configurations/ShipmentConfiguration.cs:30-45` |
| `Settlements` | `Id` PK; required `TransportOrderId`; `DistanceKm`, `BaseCost`, `AdditionalChargesTotal`, `TotalCost` decimal(18,2); `RatePerKm` decimal(18,4); `Currency` max 3; `CreatedAt`. | `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:83-107`, `src/Tms.Infrastructure/Persistence/Configurations/SettlementConfiguration.cs:9-26` |
| `AdditionalCharges` | `Id` PK; required `SettlementId`; `Description` max 200; `Amount` decimal(18,2). | `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:169-187`, `src/Tms.Infrastructure/Persistence/Configurations/SettlementConfiguration.cs:30-44` |
| `FreightRates` | `Id` PK; `VehicleType` string enum max 20; `RatePerKm` decimal(18,4); `Currency` max 3. | `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:15-28`, `src/Tms.Infrastructure/Persistence/Configurations/SettlementConfiguration.cs:47-58` |

SQLite columns for decimals and timestamps are declared as `TEXT` by the initial migration. Decimal precision is
configured as 18,2 for amounts/weights and 18,4 for rates; the Infrastructure instructions warn that SQLite's TEXT
decimal storage makes server-side decimal ordering, aggregation, and comparisons unsuitable
(`src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:15-212`,
`src/Tms.Infrastructure/AGENTS.md:9-11`). `TmsDbContext` applies UTC converters to all `DateTime` and nullable
`DateTime` properties (`src/Tms.Infrastructure/Persistence/TmsDbContext.cs:34-38`).

## Relationships and delete behavior

| Relationship | Cardinality / enforcement | Delete behavior | Evidence |
|---|---|---|---|
| Vehicle → transport orders | One vehicle may be assigned to many orders; `AssignedVehicleId` is nullable. | Restrict | `src/Tms.Infrastructure/Persistence/Configurations/TransportOrderConfiguration.cs:27-30`, `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:74-81` |
| Vehicle → reservations | One vehicle may have many reservations. | Restrict | `src/Tms.Infrastructure/Persistence/Configurations/VehicleReservationConfiguration.cs:26-29`, `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:154-160` |
| Transport order → reservations | One order may have many reservation records. | Restrict | `src/Tms.Infrastructure/Persistence/Configurations/VehicleReservationConfiguration.cs:31-34`, `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:154-166` |
| Transport order → shipment | EF model is one-to-one, and the initial migration creates a unique index on `Shipments.TransportOrderId`. | Restrict | `src/Tms.Infrastructure/Persistence/Configurations/ShipmentConfiguration.cs:18-21`, `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:123-129`, `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:234-239` |
| Vehicle → shipment | One vehicle may be referenced by many shipments. | Restrict | `src/Tms.Infrastructure/Persistence/Configurations/ShipmentConfiguration.cs:23-26`, `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:130-135` |
| Shipment → tracking events | One shipment may have many events. | Cascade | `src/Tms.Infrastructure/Persistence/Configurations/ShipmentConfiguration.cs:42-45`, `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:204-210` |
| Transport order → settlement | EF configuration models one-to-one; the unique index is created by `MakeSettlementTransportOrderIdUnique` (see below). | Restrict | `src/Tms.Infrastructure/Persistence/Configurations/SettlementConfiguration.cs:23-26`, `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:100-107`, `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:224-228` |
| Settlement → additional charges | One settlement may have many charges. | Cascade | `src/Tms.Infrastructure/Persistence/Configurations/SettlementConfiguration.cs:40-44`, `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:181-187` |

## Indexes and constraints

All eight tables have an `Id` primary key declared in `InitialCreate`
(`src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:15-212`). The migration also creates these
indexes (`src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:213-286`):

| Index | Unique? | Role / covered columns |
|---|---:|---|
| `IX_AdditionalCharges_SettlementId` | No | `AdditionalCharges.SettlementId` |
| `IX_FreightRates_VehicleType` | Yes | `FreightRates.VehicleType` |
| `IX_Settlements_TransportOrderId` | Yes (since `MakeSettlementTransportOrderIdUnique`) | `Settlements.TransportOrderId` |
| `IX_Shipments_Status` | No | `Shipments.Status` |
| `IX_Shipments_TransportOrderId` | Yes | `Shipments.TransportOrderId` |
| `IX_Shipments_VehicleId` | No | `Shipments.VehicleId` |
| `IX_TrackingEvents_ShipmentId_Timestamp` | No | `TrackingEvents(ShipmentId, Timestamp)` |
| `IX_TransportOrders_AssignedVehicleId` | No | `TransportOrders.AssignedVehicleId` |
| `IX_TransportOrders_OrderNumber` | Yes | `TransportOrders.OrderNumber` |
| `IX_TransportOrders_Status` | No | `TransportOrders.Status` |
| `IX_VehicleReservations_TransportOrderId` | No | `VehicleReservations.TransportOrderId` |
| `IX_VehicleReservations_VehicleId_Status` | No | `VehicleReservations(VehicleId, Status)` |
| `IX_Vehicles_RegistrationNumber` | Yes | `Vehicles.RegistrationNumber` |
| `IX_Vehicles_Status` | No | `Vehicles.Status` |

`Vehicle.Version` is configured as an EF optimistic concurrency token
(`src/Tms.Infrastructure/Persistence/Configurations/VehicleConfiguration.cs:24-25`). The initial migration declares
primary keys, foreign keys, indexes, and the reservation triggers described below; it does not declare SQL `CHECK`
constraints (`src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:15-289`).

## Reservation overlap triggers

`InitialCreate` creates two SQLite triggers on `VehicleReservations`
(`src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:288-289`):

- `TR_VehicleReservations_PreventOverlap_Insert` runs before inserts.
- `TR_VehicleReservations_PreventOverlap_Update` runs before updates to `Status`, `StartsAt`, `EndsAt`, or
  `VehicleId`.
- Both reject overlapping intervals only when the new row and an existing row are `Active` for the same vehicle.
  Their comparisons implement half-open intervals `[StartsAt, EndsAt)`, so adjacent reservations are permitted.
- The trigger abort message includes `NO_OVERLAPPING_RESERVATIONS`; `PersistenceGuard` recognizes that identifier and
  converts the database failure to a business-rule exception
  (`src/Tms.Infrastructure/Persistence/ReservationOverlapTriggerSql.cs:5-43`,
  `src/Tms.Core/Services/PersistenceGuard.cs:39-49`).

Vehicle assignment also performs service-level overlap checks, in addition to the database triggers and vehicle
version concurrency token (`src/Tms.Core/Services/VehicleAssignmentService.cs:180-198`,
`src/Tms.Infrastructure/Persistence/Configurations/VehicleConfiguration.cs:24-25`).

## Settlement uniqueness migration

`SettlementConfiguration` declares `TransportOrderId` unique and the model snapshot marks the index unique
(`src/Tms.Infrastructure/Persistence/Configurations/SettlementConfiguration.cs:14-26`,
`src/Tms.Infrastructure/Migrations/TmsDbContextModelSnapshot.cs:110-116`), but `InitialCreate` created
`IX_Settlements_TransportOrderId` without `unique: true` (`src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs:224-228`).
Migration `MakeSettlementTransportOrderIdUnique` drops and recreates the index as unique
(`src/Tms.Infrastructure/Migrations/20261206174034_MakeSettlementTransportOrderIdUnique.cs`); because the snapshot
already matched the model, the migration was written by hand and the snapshot is unchanged. A duplicate insert fails
with `UNIQUE constraint failed: Settlements.TransportOrderId`, which `PersistenceGuard` translates to
`SINGLE_SETTLEMENT` (`src/Tms.Core/Services/PersistenceGuard.cs:51-56`). The migration fails on a database that
already contains duplicate settlements; remove the duplicates first. See
[DEF-001](../analysis/suspected-defects.md#def-001-settlement-uniqueness-not-enforced-by-initial-migration).

## Source references

- Schema creation and indexes: `src/Tms.Infrastructure/Migrations/20261204135125_InitialCreate.cs`
- Entity mapping: `src/Tms.Infrastructure/Persistence/Configurations/`
- Trigger definitions: `src/Tms.Infrastructure/Persistence/ReservationOverlapTriggerSql.cs`
- EF context and UTC conventions: `src/Tms.Infrastructure/Persistence/TmsDbContext.cs`
- Persistence interface and save guard: `src/Tms.Core/Interfaces/ITmsDbContext.cs`,
  `src/Tms.Core/Services/PersistenceGuard.cs`

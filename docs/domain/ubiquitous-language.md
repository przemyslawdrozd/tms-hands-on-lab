# Ubiquitous Language

Shared vocabulary for the TMS lab. Use these terms consistently in code, API, UI, tests and conversations with Copilot.

## Core terms

| Term | Meaning | Implementation |
|---|---|---|
| **Transport Order** | A customer's request to move cargo from an origin to a destination within a planned period. The commercial/planning unit of work. | Entity `TransportOrder`, number format `TO-2026-0001` (`OrderNumber`, unique) |
| **Shipment** | The physical execution of a transport order: the vehicle actually on the road, with its tracking history. | Entity `Shipment` (one per order, `TransportOrderId` unique) |
| **Cargo** | The goods being transported. | **Not an entity** — fields `CargoDescription` and `CargoWeightKg` on `TransportOrder` |
| **Transport Stop** | A place where cargo is picked up or delivered. | **Not an entity** — `Origin` (pickup) and `Destination` (delivery) strings on `TransportOrder`; exactly two stops per order |
| **Carrier** | The transport company executing the transport. | **Implicit** — the company operating this TMS and owning the fleet; no Carrier entity |
| **Customer** | The party ordering the transport. | **Not an entity** — `CustomerName` string on `TransportOrder` (synthetic names) |
| **Vehicle** | A truck/van in the carrier's fleet. | Entity `Vehicle` (`RegistrationNumber` unique, `MaxCapacityKg`, `VehicleType`, `Status`, `Version` concurrency token) |
| **Vehicle Type** | Category of vehicle; determines the default freight rate. | Enum `VehicleType`: Van, LightTruck, HeavyTruck, Refrigerated |
| **Vehicle Reservation** | A booking of a vehicle for an order over the half-open period `[PlannedPickupDate, PlannedDeliveryDate)`. | Entity `VehicleReservation` (`StartsAt`, `EndsAt`, `Status`) |
| **Assignment** | Allocating a vehicle to an approved order; creates an Active reservation. | `POST /api/transport-orders/{id}/assign-vehicle` |
| **Tracking Event** | A timestamped fact about a shipment (departure, position update, delay, delivery). | Entity `TrackingEvent` (`EventType`, `Location`, `Description`, `Timestamp`) |
| **Delay Alert** | A persistent disruption notice for a transport order, linked to the shipment and the first delay event that opened it. | Entity `DelayAlert` (`TransportOrderId`, `ShipmentId`, `SourceEventId`, `Description`, `Date`, `Status`) |
| **Freight Rate** | Default price per kilometre for a vehicle type. | Entity `FreightRate` (`VehicleType` unique, `RatePerKm`, `Currency`) |
| **Settlement** | The final freight calculation for a delivered order; at most one per order. | Entity `Settlement` (`BaseCost`, `AdditionalChargesTotal`, `TotalCost`, `Currency` = `PLN`) |
| **Additional Charge** | An extra cost added to a settlement (e.g. waiting time, tolls). | Entity `AdditionalCharge` (`Description`, `Amount` > 0) |
| **Base Cost** | `round(DistanceKm × RatePerKm, 2)` | `Settlement.BaseCost` |
| **Total Cost** | `BaseCost + Σ additional charge amounts` | `Settlement.TotalCost` |

## Transport Order vs Shipment

These are **different concepts** and must not be used interchangeably:

| | Transport Order | Shipment |
|---|---|---|
| Represents | *What* should be transported, for *whom*, *when* (plan & commitment) | *How it actually happens* on the road (execution) |
| Created | When the customer request is entered (`Draft`) | When the shipment is started (`Assigned → InTransit`) |
| Exists for | Every order, including cancelled ones | Only orders that started transport |
| Statuses | Draft → Approved → Assigned → InTransit → Delivered → Settled, or Cancelled | InTransit → Delivered |
| Carries | Customer, cargo, stops, planned dates, assigned vehicle, cancellation reason | Vehicle, start/delivery timestamps, tracking events |

One order has **zero or one** shipment.

## Statuses

**TransportOrderStatus**

| Status | Meaning |
|---|---|
| Draft | Entered, editable, not yet approved |
| Approved | Accepted for execution; waiting for a vehicle |
| Assigned | A vehicle is reserved for the planned period |
| InTransit | Shipment started; goods on the road |
| Delivered | Goods delivered; awaiting settlement |
| Settled | Settlement created (final) |
| Cancelled | Cancelled before transport started (final) |

**VehicleStatus**

| Status | Meaning | Set by |
|---|---|---|
| Available | Not committed; can be assigned. `Reserved`/`InTransit` vehicles can also be assigned for a non-overlapping period (BR-003). | System or manual |
| Reserved | Has at least one active reservation, not on the road | System |
| InTransit | Executing a shipment | System |
| Maintenance | Temporarily unavailable | Manual |
| OutOfService | Not usable | Manual |

**ReservationStatus**: `Active` (blocks the period), `Released` (order cancelled), `Completed` (shipment delivered).

**ShipmentStatus**: `InTransit`, `Delivered`.

**TrackingEventType**: `ShipmentStarted` and `ShipmentDelivered` (system-generated), `VehicleDeparted`,
`LocationUpdated`, `ShipmentDelayed` (may be added manually while the shipment is InTransit).

**DelayAlertStatus**: `Open`, `Resolved`. BR-011 permits at most one `Open` alert per transport order; delivery
resolves it in the accepted lifecycle. Tickets 01 and 02 implement alert creation, replay handling, uniqueness and
resolution on delivery.

## Conventions

- All timestamps are UTC; weights in kg; distances in km; money in `PLN`, `decimal`, rounded to 2 decimal places
  with `MidpointRounding.AwayFromZero`.
- Rule identifiers `BR-001` … `BR-011` and `LIFECYCLE` are used in business-rule documentation and tests. BR-011's
  successful replay behavior does not add a `ruleId` to the API response; see [business-rules.md](business-rules.md).

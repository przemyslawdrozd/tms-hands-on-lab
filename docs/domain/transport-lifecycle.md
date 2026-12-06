# Transport Order Lifecycle

Lifecycle transitions are methods on `TransportOrder` (`Approve()`, `AssignVehicle(...)`, `StartShipment()`,
`MarkDelivered()`, `MarkSettled()`, `Cancel(reason)`). There is **no "set status" API**; any other transition throws
`InvalidStatusTransitionException` (HTTP 409, `ruleId: LIFECYCLE`, or the specific BR id — see [business-rules.md](business-rules.md)).

```mermaid
stateDiagram-v2
    [*] --> Draft: Create order
    Draft --> Approved: Approve
    Approved --> Assigned: Assign vehicle (BR-001, BR-002, BR-003, BR-010)
    Assigned --> InTransit: Start shipment (BR-004, BR-010, BR-003)
    InTransit --> Delivered: Deliver shipment
    Delivered --> Settled: Create settlement (BR-006, BR-007)
    Draft --> Cancelled: Cancel
    Approved --> Cancelled: Cancel
    Assigned --> Cancelled: Cancel (releases reservation, BR-005)
    Settled --> [*]
    Cancelled --> [*]
```

## Transitions

| From | Operation | To | API | Rules |
|---|---|---|---|---|
| – | Create | Draft | `POST /api/transport-orders` | BR-008, BR-009 |
| Draft | Edit (no status change) | Draft | `PUT /api/transport-orders/{id}` | BR-008, BR-009 |
| Draft | Approve | Approved | `POST /api/transport-orders/{id}/approve` | LIFECYCLE |
| Approved | Assign vehicle | Assigned | `POST /api/transport-orders/{id}/assign-vehicle` | BR-001, BR-002, BR-003, BR-010 |
| Assigned | Start shipment | InTransit | `POST /api/transport-orders/{id}/start-shipment` | BR-004, BR-010, BR-003 (vehicle already in another `InTransit` shipment) |
| InTransit | Deliver shipment | Delivered | `POST /api/shipments/{id}/deliver` | LIFECYCLE |
| Delivered | Create settlement | Settled | `POST /api/transport-orders/{id}/settlement` | BR-007 (checked first), BR-006, BR-009 |
| Draft / Approved / Assigned | Cancel | Cancelled | `POST /api/transport-orders/{id}/cancel` | BR-005 |

## Side effects

| Operation | Effects (single transaction) |
|---|---|
| Assign vehicle | Create `Active` reservation `[PlannedPickupDate, PlannedDeliveryDate)`; order → Assigned (`AssignedVehicleId` set); vehicle → Reserved if it was Available (a Reserved/InTransit vehicle keeps its status); `Vehicle.Version++` |
| Start shipment | Create `Shipment` (InTransit, `StartedAt`) + `ShipmentStarted` tracking event (location = origin); order → InTransit; vehicle → InTransit; `Vehicle.Version++`. The reservation stays `Active` until delivery. Response 201. |
| Add tracking event | Only while shipment is InTransit (else 409 `LIFECYCLE`); only `VehicleDeparted`, `LocationUpdated`, `ShipmentDelayed` (system types → 400, no ruleId). A timestamped `ShipmentDelayed` creates a linked `Open` alert atomically; an exact replay returns the original event with 200; later delay events do not replace the open alert's source (BR-011). |
| Deliver shipment | Only while shipment is InTransit (else 409 `LIFECYCLE`). `ShipmentDelivered` event (default location = destination); shipment → Delivered (`DeliveredAt`); order → Delivered; the associated `Open` delay alert → `Resolved`; reservation → Completed; vehicle → Available, or Reserved if it still has other active reservations; `Vehicle.Version++`. These changes are committed atomically. |
| Cancel | Order → Cancelled (`CancellationReason`; `AssignedVehicleId` is **kept** for history); active reservation → Released (`ReleasedAt`); vehicle Reserved → Available if no other active reservations remain (other vehicle statuses unchanged), `Vehicle.Version++` |
| Create settlement | Settlement + additional charges stored atomically; order → Settled |

## Delay alert lifecycle

A delay alert has a lifecycle separate from the shipment and transport-order status transitions. BR-011 defines
`Open → Resolved` when the associated shipment is delivered. Ticket 01 adds the `Open`/`Resolved` states and
implements atomic alert creation, exact replay handling and one-open-alert-per-order enforcement. Delivery resolves
the associated open alert in the same transaction as the shipment, transport-order, reservation and vehicle changes.

### Resulting vehicle status

```mermaid
stateDiagram-v2
    Available --> Reserved: Assign
    Reserved --> Reserved: Assign (another, non-overlapping period)
    Reserved --> InTransit: Start shipment
    InTransit --> InTransit: Assign (another, non-overlapping period)
    InTransit --> Available: Deliver (no other active reservations)
    InTransit --> Reserved: Deliver (other active reservations)
    Reserved --> Available: Cancel (no other active reservations)
    Available --> Maintenance: Manual
    Available --> OutOfService: Manual
    Maintenance --> Available: Manual
    OutOfService --> Available: Manual
    Maintenance --> OutOfService: Manual
    OutOfService --> Maintenance: Manual
```

Manual status changes (`PUT /api/vehicles/{id}`):

- Requesting `Reserved` or `InTransit` → 400 (system-managed states).
- `Maintenance`/`OutOfService` for a vehicle that is Reserved/InTransit or has an active reservation → 409 `BR-010`.
- Any other status change of a Reserved/InTransit vehicle (e.g. manually back to `Available`) → 409 `LIFECYCLE`.
- Hence the manual transitions shown above are only possible for vehicles without commitments.

## Forbidden transitions (409)

- Any skip of a step, e.g. Draft → Assigned, Approved → InTransit, Assigned → Delivered, InTransit → Settled.
- Any backward move, e.g. Approved → Draft, InTransit → Assigned, Settled → Delivered.
- Anything out of `Settled` or `Cancelled` (final states), including a second settlement (BR-007).
- Cancelling `InTransit`, `Delivered`, `Settled` or `Cancelled` orders (BR-005).
- Editing (`PUT`) an order in any status other than `Draft` (`LIFECYCLE`).
- Adding a tracking event to, or delivering, a shipment that is not `InTransit` (`LIFECYCLE`).
- Direct status assignment — no endpoint exists.

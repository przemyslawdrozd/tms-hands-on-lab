# Transport-order lifecycle

## State diagram

The diagram shows the implemented transport-order status transitions. Every transition not shown is rejected.
Editing a Draft is a same-state operation, not a status transition.

```mermaid
stateDiagram-v2
    [*] --> Draft: create
    Draft --> Draft: edit details
    Draft --> Approved: approve
    Approved --> Assigned: assign vehicle
    Assigned --> InTransit: start shipment
    InTransit --> Delivered: deliver shipment
    Delivered --> Settled: create settlement
    Draft --> Cancelled: cancel
    Approved --> Cancelled: cancel
    Assigned --> Cancelled: cancel
```

Evidence for the complete transition table: `src/Tms.Core/Models/TransportOrder.cs:50-169` and
`tests/Tms.UnitTests/Domain/TransportOrderLifecycleTests.cs:22-95`.

## State meaning and coordinated records

| Order state | Meaning and coordinated changes |
|---|---|
| **Draft** | Created order; no assigned vehicle. Details may be edited only while Draft. |
| **Approved** | Approved order; eligible for assignment. |
| **Assigned** | Vehicle is attached to the order and an Active reservation covers `[PlannedPickupDate, PlannedDeliveryDate)`. An Available vehicle becomes Reserved. |
| **InTransit** | A Shipment is created in InTransit with a ShipmentStarted tracking event; its vehicle becomes InTransit. The reservation remains Active until delivery. |
| **Delivered** | Shipment becomes Delivered, receives DeliveredAt and a ShipmentDelivered event; order becomes Delivered; the reservation becomes Completed. The vehicle becomes Available unless another Active reservation remains, in which case it remains Reserved. |
| **Settled** | A Settlement is stored and the Delivered order advances to Settled. |
| **Cancelled** | Order is cancelled from Draft, Approved or Assigned. If an Active reservation exists, it is Released and receives ReleasedAt; a Reserved vehicle becomes Available only when no other Active reservation remains. |

The assignment, start, delivery, cancellation and settlement operations save coordinated changes transactionally:
`src/Tms.Core/Services/VehicleAssignmentService.cs:22-68`,
`src/Tms.Core/Services/ShipmentService.cs:67-124,184-237`,
`src/Tms.Core/Services/TransportOrderService.cs:112-147` and
`src/Tms.Core/Services/SettlementService.cs:36-85`.
End-to-end integration coverage is in `tests/Tms.IntegrationTests/TransportOrderLifecycleTests.cs:67-103,146-171,207-299,301-321`.

## Transition gates and HTTP behavior

| Operation | Required order state | Success response | Rejected response |
|---|---|---|---|
| Create | — | `201 Created`, status Draft | Invalid input: `400` Validation Problem Details |
| Edit details | Draft | `200 OK` | Other state: `409`, `ruleId: LIFECYCLE` |
| Approve | Draft | `200 OK` | Other state: `409`, `ruleId: LIFECYCLE` |
| Assign vehicle | Approved | `200 OK` | State gate: `409`, `ASSIGN_ONLY_APPROVED`; other assignment gates have their own rule IDs |
| Start shipment | Assigned and has a vehicle | `201 Created` | State/vehicle gate: `409`, `START_ONLY_ASSIGNED` |
| Deliver shipment | Shipment InTransit (order InTransit) | `200 OK` | Other shipment state: `409`, `ruleId: LIFECYCLE` |
| Create settlement | Delivered | `201 Created` | A repeated request for an already settled order: `409`, `SINGLE_SETTLEMENT`; the existing settlement is unchanged. See [DEF-001](../analysis/suspected-defects.md#def-001-settlement-uniqueness-not-enforced-by-initial-migration). |
| Cancel | Draft, Approved or Assigned | `200 OK` | Other state: `409`, `CANCELLATION_RESTRICTED` |

Controller routes and declared response statuses: `src/Tms.Api/Controllers/TransportOrdersController.cs:30-99` and
`src/Tms.Api/Controllers/ShipmentsController.cs:34-50`. The exception handler maps validation to HTTP 400 with field
`errors` and optional `ruleId`; lifecycle/business violations map to HTTP 409 with `ruleId`:
`src/Tms.Api/Middleware/TmsExceptionHandler.cs:42-120`. Problem Details are customized with `instance` and `traceId`:
`src/Tms.Api/Configuration/ApiConfiguration.cs:22-30`.

## Evidence and status

- **Confirmed:** The transition table is implemented through `TransportOrder` lifecycle methods; tests enumerate every
  status/operation pair, verify allowed and forbidden transitions, and confirm the order timestamp changes only for
  allowed operations (`tests/Tms.UnitTests/Domain/TransportOrderLifecycleTests.cs:22-108`).
- **Confirmed:** The normal HTTP journey, including persisted reservation/shipment/settlement side effects, is covered
  by `tests/Tms.IntegrationTests/TransportOrderLifecycleTests.cs:23-321`.
- **Assumption:** Each side record's status changes are intended to remain coupled atomically to the order transition.
  The service uses transactions, but this documentation infers the domain contract from implementation.

## Assumptions and questions

1. The lifecycle applies to one complete order; no partial delivery, split shipment or partial settlement operation is
   represented in the current model.
2. Is an Assigned order cancellable even after its planned pickup time if the shipment has not been started? The
   current status-only gate allows cancellation.
3. Should an order's status be the authoritative lifecycle state, or should shipment/reservation state transitions be
   allowed independently through future API operations? The present API coordinates them but persistence does not
   encode every cross-entity invariant.

# TMS ubiquitous language

This glossary records the terms used by the current TMS implementation. It describes the implemented vocabulary, not
a proposed DDD architecture. Evidence references point to the current source tree (`path:line`).

| Term | Meaning in this system | Evidence |
|---|---|---|
| **Transport order** | A customer's planned road movement, with customer, origin, destination, cargo, weight, distance and planned pickup/delivery times. It is the root whose status follows the order lifecycle. | `src/Tms.Core/Models/TransportOrder.cs:10-42` |
| **Order number** | A generated business identifier in the form `TO-{year}-{sequence}`. The database requires it to be unique. | `src/Tms.Core/Services/TransportOrderService.cs:159-177`; `src/Tms.Infrastructure/Persistence/Configurations/TransportOrderConfiguration.cs:15` |
| **Draft** | Initial transport-order state. Details can be edited only in this state; approval advances it. | `src/Tms.Core/Models/TransportOrder.cs:53-86` |
| **Approval** | The transition from Draft to Approved that makes an order eligible for vehicle assignment. | `src/Tms.Core/Models/TransportOrder.cs:81-97` |
| **Vehicle** | A fleet unit with a registration number, type, maximum cargo capacity and operational status. Maintenance and OutOfService vehicles are not in service. | `src/Tms.Core/Models/Vehicle.cs:5-35`; `src/Tms.Core/Enums/VehicleStatus.cs:3` |
| **Vehicle assignment** | Linking an Approved order to a capable, in-service vehicle. The operation also creates an Active reservation for the order's planned time window and moves an Available vehicle to Reserved. | `src/Tms.Core/Services/VehicleAssignmentService.cs:22-68` |
| **Vehicle reservation** | A vehicle's scheduled commitment to an order. Its time interval is half-open, `[StartsAt, EndsAt)`: adjacent intervals may touch without overlapping. Active reservations block overlapping use; Released and Completed reservations do not. | `src/Tms.Core/Models/VehicleReservation.cs:6-30`; `src/Tms.Infrastructure/Persistence/ReservationOverlapTriggerSql.cs:12-42` |
| **Shipment** | The execution record created when an Assigned order starts. It has its own status, vehicle and tracking-event history; delivery updates both shipment and order. | `src/Tms.Core/Services/ShipmentService.cs:67-124,184-237`; `src/Tms.Core/Models/Shipment.cs:5-21` |
| **Tracking event** | A timestamped shipment event. The system creates ShipmentStarted and ShipmentDelivered events; a user may add VehicleDeparted, LocationUpdated or ShipmentDelayed while a shipment is InTransit. | `src/Tms.Core/Services/ShipmentService.cs:17-22,108-117,131-180,211-220`; `src/Tms.Core/Enums/TrackingEventType.cs:3` |
| **Delivery** | The successful completion of an InTransit shipment: the shipment and order become Delivered, a delivery event is recorded, the reservation is completed and the vehicle is made Available or remains Reserved for another active reservation. | `src/Tms.Core/Services/ShipmentService.cs:184-237` |
| **Settlement** | The financial record created for a Delivered order. It stores distance, rate, base cost, additional charges, total and currency; creation advances the order to Settled. | `src/Tms.Core/Services/SettlementService.cs:36-85`; `src/Tms.Core/Models/Settlement.cs:3-30` |
| **Additional charge** | A described monetary amount attached to a settlement. Amounts are rounded to two decimal places before totals are calculated. | `src/Tms.Core/Services/SettlementService.cs:118-128`; `src/Tms.Core/Models/AdditionalCharge.cs:3-13` |
| **Freight rate** | A default per-kilometre rate looked up by the assigned vehicle's type when the settlement request omits a rate. | `src/Tms.Core/Services/SettlementService.cs:91-103`; `src/Tms.Infrastructure/Persistence/Configurations/SettlementConfiguration.cs:47-57` |
| **Business rule ID (`ruleId`)** | A stable machine-readable identifier returned with some validation or conflict responses. Existing identifiers are declared in `BusinessRuleIds`; implicit implementation rules documented separately use provisional `IMPLICIT-*` labels that are not emitted by the API. | `src/Tms.Core/BusinessRuleIds.cs:4-16`; `src/Tms.Api/Middleware/TmsExceptionHandler.cs:42-120` |
| **Problem Details** | The API's RFC 9457 error format. The response includes the request path as `instance` and a trace identifier; validation responses can include `errors` and optional `ruleId`. | `src/Tms.Api/Configuration/ApiConfiguration.cs:22-30`; `src/Tms.Api/Middleware/TmsExceptionHandler.cs:42-120` |

## Status and source notes

“Confirmed” in the companion domain documents means the behavior is present in the current code and, where noted, tests.
It does not imply approval by a product owner. `Assumption` marks policy inferred from implementation where no explicit
domain decision was found; `Open` marks behavior whose expected contract cannot be settled from the code/tests.
See [transport lifecycle](transport-lifecycle.md) and [business rules](business-rules.md).

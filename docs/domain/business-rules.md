# Business Rules

Binding rule catalogue for Phase 1 (from [`phase-01-implementation-plan.md`](../planning/phase-01-implementation-plan.md) §5–6).
Business-rule violations return an RFC 9457 Problem Details response (`application/problem+json`) whose `ruleId` identifies the rule.

| HTTP | Meaning | `ruleId` |
|---|---|---|
| 400 | Input validation (`ValidationProblemDetails` with `errors`) | `BR-008`, `BR-009` |
| 404 | Entity not found | – |
| 409 | Business rule / lifecycle violation, concurrency conflict, unique violation | `BR-00x` or `LIFECYCLE` |

Exceptions (`Tms.Core/Exceptions`): `BusinessRuleViolationException(ruleId, message)` → 409,
`InvalidStatusTransitionException` → 409 (`ruleId` is `LIFECYCLE` by default, or a specific rule such as `BR-001`),
`RequestValidationException(ruleId?, errors)` → 400 (`ruleId` is set only for BR-008/BR-009; plain field validation
such as required fields, max lengths or a duplicate registration number has no `ruleId`),
`NotFoundException` → 404. Mapping is central in `Tms.Api/Middleware` (`IExceptionHandler`).

---

## BR-001 — Vehicle assignment only to an Approved order

- **Description:** A vehicle can be assigned only to a transport order with status `Approved`.
- **Rationale:** Only accepted orders may consume fleet capacity; prevents reserving vehicles for drafts or orders already in progress.
- **Enforcement:** `TransportOrder.EnsureCanAssignVehicle()` and `AssignVehicle(...)`, called by
  `VehicleAssignmentService`. The check runs after the order and vehicle are loaded (404 first) and before BR-010,
  BR-002 and BR-003.
- **Result:** 409, `ruleId: BR-001`.
- **Examples:** ✅ Assign vehicle to an `Approved` order → `Assigned`. ❌ Assign to a `Draft`, `Assigned` or `Cancelled` order → 409.
- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `DomainBusinessRuleTests.AssignVehicle_OrderNotApproved_ThrowsBR001`, `DomainBusinessRuleTests.AssignVehicle_ApprovedOrder_SetsVehicleAndAssigned_BR001`, `VehicleAssignmentServiceTests.AssignVehicle_OrderNotApproved_ThrowsBR001`, `VehicleAssignmentServiceTests.AssignVehicle_ApprovedOrder_CreatesActiveReservationAndUpdatesStatuses`.
  - Integration (`tests/Tms.IntegrationTests`): `ErrorHandlingTests.BusinessRuleViolation_Returns409WithRuleId` (Draft order case), `TransportOrderLifecycleTests.AssignVehicle_PersistsActiveReservation_AndUpdatesStatuses`.

## BR-002 — Cargo weight must not exceed vehicle capacity

- **Description:** `CargoWeightKg` of the order ≤ `MaxCapacityKg` of the vehicle. Also checked when a vehicle's capacity is
  updated while it has active reservations: capacity may not drop below a reserved order's cargo weight.
- **Rationale:** Overloading is illegal and unsafe.
- **Enforcement:** Assignment service; vehicle update (`PUT /api/vehicles/{id}`).
- **Result:** 409, `ruleId: BR-002`.
- **Examples:** ✅ 1 000 kg cargo on a 1 200 kg van; 1 200 kg on a 1 200 kg van (equal is allowed). ❌ 5 000 kg cargo on a 1 200 kg van → 409.
  ❌ Reducing a vehicle's capacity to 4 000 kg while it holds an active reservation for 5 000 kg → 409.
- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `VehicleAssignmentServiceTests.AssignVehicle_CargoExceedsCapacity_ThrowsBR002`, `VehicleAssignmentServiceTests.AssignVehicle_CargoEqualToCapacity_Succeeds_BR002`, `VehicleServiceTests.Update_CapacityBelowReservedCargo_ThrowsBR002`.
  - Integration (`tests/Tms.IntegrationTests`): `ErrorHandlingTests.BusinessRuleViolation_Returns409WithRuleId` (heavy order on small van), `SeedDataTests.Seed_ContainsDemoVehiclesForCapacityRule`.

## BR-003 — No overlapping active reservations per vehicle

- **Description:** Two `Active` reservations of the same vehicle may not overlap. Reservations are half-open intervals
  `[StartsAt, EndsAt)` = `[PlannedPickupDate, PlannedDeliveryDate)`; intervals overlap when `a.Start < b.End && b.Start < a.End`.
  Touching boundaries (one ends exactly when the next starts) do **not** collide. `Released` and `Completed` reservations are ignored.
- **Rationale:** A vehicle cannot be in two places at once; double booking is the most costly planning error.
- **Enforcement (defence in depth):**
  1. **Service check** inside a database transaction (query active reservations of the vehicle for overlap).
  2. **Optimistic concurrency:** `Vehicle.Version` is a concurrency token. `Vehicle.Touch()` increments it on every
     change of the vehicle: assignment, shipment start, delivery, cancellation and manual update (new vehicles start with
     `Version = 1`). When two
     assigners race for the same vehicle, one `SaveChanges` fails with `DbUpdateConcurrencyException` → 409.
  3. **Database guarantee:** two SQLite triggers on `VehicleReservations`, created in the `InitialCreate` migration:
     `BEFORE INSERT` and `BEFORE UPDATE OF Status, StartsAt, EndsAt, VehicleId`. They abort with `BR-003: …` when an
     `Active` reservation would overlap another active reservation of the same vehicle. The abort is translated to
     409 `BR-003`.
  See [ADR-0007](../decisions/0007-reservation-concurrency-strategy.md).
- **Result:** 409, `ruleId: BR-003`, for both overlaps and concurrency conflicts. **Start shipment** also reports
  `BR-003` when the assigned vehicle is already carrying another `InTransit` shipment.
- **Examples:** Existing active reservation `[2027-01-10T08:00Z, 2027-01-12T08:00Z)`.
  ✅ New `[2027-01-12T08:00Z, 2027-01-13T08:00Z)` (touching). ✅ Any period if the existing reservation is `Released`.
  ❌ New `[2027-01-11T00:00Z, 2027-01-14T00:00Z)` → 409. ❌ Two simultaneous assignments of the same vehicle → exactly one succeeds, the other gets 409.
- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `VehicleAssignmentServiceTests.AssignVehicle_OverlappingActiveReservation_ThrowsBR003`, `AssignVehicle_TouchingBoundaries_IsAllowed_BR003`, `AssignVehicle_OverlapWithReleasedReservation_IsAllowed_BR003`, `DatabaseTrigger_RejectsOverlappingActiveReservationInsert_BR003`, `DatabaseTrigger_AllowsTouchingReservationInsert_BR003`, `ConcurrentVehicleModification_IsRejectedByVersionToken_BR003`; `ReservationOverlapAndMoneyTests.Overlaps_UsesHalfOpenIntervals_BR003`; `DomainBusinessRuleTests.Vehicle_Touch_IncrementsConcurrencyVersion_BR003`.
  - Integration (`tests/Tms.IntegrationTests`): `TransportOrderLifecycleTests.AssignVehicle_OverlappingPeriod_Returns409BR003_AndKeepsSingleReservation`, `TransportOrderLifecycleTests.AssignVehicle_TouchingBoundary_IsAllowed`, `ConcurrencyTests.ParallelAssign_OverlappingOrdersToSameVehicle_ExactlyOneSucceeds`, `ConcurrencyTests.ParallelAssign_NonOverlappingOrdersToSameVehicle_BothSucceed`, `DatabaseConstraintTests.InsertingOverlappingActiveReservation_IsRejectedByTrigger`, `DatabaseConstraintTests.ReactivatingReservationIntoOverlap_IsRejectedByUpdateTrigger`, `DatabaseConstraintTests.Trigger_AllowsTouchingAndInactiveReservations`, `DatabaseConstraintTests.StaleVehicleVersion_ThrowsConcurrencyException`.
  - Start-shipment `BR-003` check (vehicle already on another `InTransit` shipment): `ErrorHandlingTests.StartShipment_VehicleStillOnAnotherShipment_Returns409BR003`.

## BR-004 — Shipment starts only for an Assigned order with a vehicle

- **Description:** A shipment can be started only when the order is `Assigned` and has an assigned vehicle.
- **Rationale:** Execution requires a committed plan and a reserved vehicle.
- **Enforcement:** `TransportOrder.EnsureCanStartShipment()` and `StartShipment()`, called by `ShipmentService`.
  The checks run in this order: 404 → BR-004 → BR-010 (the vehicle is in service) → BR-003 (the vehicle is not in
  another active shipment).
- **Result:** 409, `ruleId: BR-004`.
- **Examples:** ✅ Start shipment on an `Assigned` order → `Shipment` created, order `InTransit`. ❌ Start on `Approved` or `InTransit` → 409.
- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `DomainBusinessRuleTests.StartShipment_WrongStatus_ThrowsBR004`, `DomainBusinessRuleTests.StartShipment_AssignedWithoutVehicle_ThrowsBR004`, `ShipmentServiceTests.StartShipment_OrderNotAssigned_ThrowsBR004`, `ShipmentServiceTests.StartShipment_AssignedOrderWithoutVehicle_ThrowsBR004`, `ShipmentServiceTests.StartShipment_Twice_ThrowsBR004`, `ShipmentServiceTests.StartShipment_AssignedOrder_CreatesShipmentAndStartedEvent`.
  - Integration (`tests/Tms.IntegrationTests`): `ErrorHandlingTests.BusinessRuleViolation_Returns409WithRuleId` (start on Approved order), `TransportOrderLifecycleTests.StartShipment_CreatesShipmentAndStartedEvent`.

## BR-005 — Cancellation only before transport starts

- **Description:** Orders in `InTransit`, `Delivered`, `Settled` (and already `Cancelled`) cannot be cancelled.
  Cancelling an `Assigned` order has these effects:
  - Its active reservation is released (`Released`, with `ReleasedAt` set).
  - The vehicle switches from `Reserved` to `Available` if it has no other active reservations. Vehicles in other
    statuses are left unchanged.
  - `AssignedVehicleId` is **kept** on the cancelled order, for history.
  - An optional reason is stored in `CancellationReason`: max 500 characters, trimmed, and stored as `null` if blank.
- **Rationale:** Goods already on the road cannot be "un-shipped"; released capacity must become usable again.
- **Enforcement:** `TransportOrder.Cancel(reason)` + cancellation service.
- **Result:** 409, `ruleId: BR-005`.
- **Examples:** ✅ Cancel `Draft`, `Approved` or `Assigned` order. ❌ Cancel `InTransit` / `Delivered` / `Settled` / `Cancelled` order → 409.
- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `DomainBusinessRuleTests.Cancel_StartedOrFinishedOrder_ThrowsBR005`, `DomainBusinessRuleTests.Cancel_DraftOrder_SetsCancelledAndNormalizedReason_BR005`, `TransportOrderServiceTests.Cancel_AssignedOrder_ReleasesReservationAndVehicleBecomesAvailable_BR005`, `TransportOrderServiceTests.Cancel_AssignedOrder_VehicleWithOtherReservation_StaysReserved_BR005`, `TransportOrderServiceTests.Cancel_InTransitDeliveredSettledOrCancelled_ThrowsBR005`, `TransportOrderServiceTests.Cancel_InTransitOrder_KeepsReservationAndShipment_BR005`, `TransportOrderServiceTests.Cancel_OrderWithoutReservation_BecomesCancelled_BR005`.
  - Integration (`tests/Tms.IntegrationTests`): `ErrorHandlingTests.BusinessRuleViolation_Returns409WithRuleId` (InTransit and Settled cases), `TransportOrderLifecycleTests.Cancel_AssignedOrder_ReleasesReservationAndVehicle`.

## BR-006 — Settlement only for Delivered orders

- **Description:** A settlement can be created only for an order with status `Delivered`.
- **Rationale:** Freight is billed only after the service has been performed.
- **Enforcement:** Settlement service. This check runs **after** BR-007, so a second settlement request for an
  already `Settled` order returns `BR-007`, not `BR-006`.
- **Result:** 409, `ruleId: BR-006`.
- **Examples:** ✅ Settle a `Delivered` order → order `Settled`. ❌ Settle an `InTransit` or `Approved` order → 409.
- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `DomainBusinessRuleTests.EnsureCanBeSettled_NotDelivered_ThrowsBR006`, `SettlementServiceTests.Create_OrderNotDelivered_ThrowsBR006`.
  - Integration (`tests/Tms.IntegrationTests`): `ErrorHandlingTests.BusinessRuleViolation_Returns409WithRuleId` (InTransit order case).

## BR-007 — One settlement per order

- **Description:** An order has at most one settlement; a repeated request returns 409 and never double-charges.
- **Rationale:** Prevents duplicate billing (e.g. double click, retry).
- **Enforcement:** Settlement service check (before BR-006) **plus** a **unique index** on `Settlements.TransportOrderId`;
  a resulting `DbUpdateException` (unique violation) is mapped to 409.
- **Result:** 409, `ruleId: BR-007`.
- **Examples:** ✅ First settlement of a delivered order → 201. ❌ Second settlement for the same order → 409, the existing settlement is unchanged.
- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `SettlementServiceTests.Create_Twice_ThrowsBR007_AndChargesOnlyOnce`, `SettlementServiceTests.UniqueIndex_SecondSettlementForOrder_IsTranslatedToBR007`.
  - Integration (`tests/Tms.IntegrationTests`): `TransportOrderLifecycleTests.CreateSettlement_Twice_Returns409BR007_AndStoresOnlyOneSettlement`, `ConcurrencyTests.ParallelSettlement_OfSameOrder_CreatesExactlyOneSettlement`, `DatabaseConstraintTests.InsertingSecondSettlementForOrder_IsRejectedByUniqueIndex`, `ErrorHandlingTests.BusinessRuleViolation_Returns409WithRuleId` (Settled order case).

## BR-008 — Delivery date after pickup date

- **Description:** `PlannedDeliveryDate` must be strictly greater than `PlannedPickupDate`.
- **Rationale:** A zero/negative-length transport period is meaningless and would break reservation intervals (BR-003).
- **Enforcement:**
  - Validation on order create (`POST`) and update (`PUT`), with the error on field `plannedDeliveryDate`.
  - `GET /api/vehicles/available` when `to <= from`, with the error on field `to`.
- **Result:** 400 `ValidationProblemDetails`, `ruleId: BR-008`.
- **Examples:** ✅ Pickup `2027-01-10T08:00Z`, delivery `2027-01-11T16:00Z`. ❌ Delivery equal to or before pickup → 400.
- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `TransportOrderServiceTests.Create_DeliveryNotAfterPickup_ThrowsBR008`, `TransportOrderServiceTests.Create_DeliveryOneTickAfterPickup_IsAccepted_BR008`, `TransportOrderServiceTests.Update_DeliveryBeforePickup_ThrowsBR008`, `VehicleAssignmentServiceTests.GetAvailableVehicles_ToNotAfterFrom_ThrowsBR008`.
  - Integration (`tests/Tms.IntegrationTests`): `ErrorHandlingTests.CreateOrder_DeliveryNotAfterPickup_Returns400BR008`, `ErrorHandlingTests.AvailableVehicles_WithoutCriteriaOrWithInvalidPeriod_Returns400`.

## BR-009 — Positive quantities and amounts

- **Description:** `CargoWeightKg`, `DistanceKm`, `MaxCapacityKg`, `RatePerKm` and additional charge amounts must be > 0.
- **Rationale:** Zero or negative values produce invalid capacity checks and costs.
- **Enforcement:** Request validation, plus two special cases:
  - `GET /api/vehicles/available` rejects a negative `minCapacityKg`. A value of 0 is allowed.
  - Settlement creation returns 400 `BR-009` on `ratePerKm` when no rate is given and no freight rate can be
    determined, for example because there is no assigned vehicle.
- **Result:** 400 `ValidationProblemDetails`, `ruleId: BR-009`.
- **Examples:** ✅ `cargoWeightKg: 0.5`. ❌ `distanceKm: 0`, `maxCapacityKg: -100`, charge `amount: 0` → 400.
- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `TransportOrderServiceTests.Create_NonPositiveWeightOrDistance_ThrowsBR009`, `TransportOrderServiceTests.Update_NonPositiveWeight_ThrowsBR009`, `VehicleServiceTests.Create_NonPositiveCapacity_ThrowsBR009`, `VehicleServiceTests.Update_NonPositiveCapacity_ThrowsBR009`, `SettlementServiceTests.Create_NonPositiveRate_ThrowsBR009`, `SettlementServiceTests.Create_NonPositiveChargeAmount_ThrowsBR009`, `SettlementServiceTests.Create_WithoutRateAndNoFreightRate_ThrowsValidation`.
  - Integration (`tests/Tms.IntegrationTests`): `ErrorHandlingTests.CreateOrder_NonPositiveValues_Returns400BR009`, `ErrorHandlingTests.CreateVehicle_NonPositiveCapacity_Returns400BR009`, `ErrorHandlingTests.CreateSettlement_NonPositiveRateOrCharge_Returns400BR009_WithoutSettling`.

## BR-010 — Unavailable vehicles cannot be used

- **Description:** Vehicles in `Maintenance` or `OutOfService` cannot be assigned to an order or used to start a shipment.
  Conversely, `PUT /api/vehicles/{id}` cannot switch a vehicle with commitments to `Maintenance`/`OutOfService`. A
  vehicle has commitments when its status is `Reserved`/`InTransit` or it has any active reservation.
- **Rationale:** Unroadworthy vehicles must not be planned or dispatched.
- **Enforcement:** Assignment service, shipment start, vehicle update.
- **Result:** 409, `ruleId: BR-010`.
- **Examples:** ✅ Assign an `Available` vehicle. ❌ Assign a `Maintenance` vehicle → 409. ❌ Start a shipment whose assigned vehicle was meanwhile set to `OutOfService` → 409.
- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `DomainBusinessRuleTests.Vehicle_IsInService_FalseForMaintenanceAndOutOfService_BR010`, `VehicleAssignmentServiceTests.AssignVehicle_VehicleNotInService_ThrowsBR010`, `VehicleAssignmentServiceTests.GetAvailableVehicles_ExcludesBusyOutOfServiceAndTooSmallVehicles`, `ShipmentServiceTests.StartShipment_VehicleNotInService_ThrowsBR010`, `VehicleServiceTests.Update_ToNotInServiceWithActiveReservation_ThrowsBR010`, `VehicleServiceTests.Update_AvailableToMaintenanceWithoutReservations_Succeeds_BR010`.
  - Integration (`tests/Tms.IntegrationTests`): `ErrorHandlingTests.BusinessRuleViolation_Returns409WithRuleId` (Maintenance vehicle case).

## BR-011 — Delay alert identity, uniqueness and resolution

- **Description:** A `ShipmentDelayed` tracking event with a timestamp creates a linked `Open` delay alert unless an
  alert is already open for its transport order. While open, the alert retains its first source event. An exact
  replay (same shipment, event type, location, description and normalized timestamp) returns the existing event
  successfully without adding another event or alert. A different delay event is still recorded, but does not
  replace the open alert. The alert description copies the event description, or uses `Shipment delay reported`
  when it is blank. The alert date is the normalized event timestamp. The accepted lifecycle resolves an alert
  when its shipment is delivered.
- **Rationale:** Dispatchers need a durable disruption signal without duplicate alerts from request retries or
  multiple delay updates for the same order.
- **Enforcement:** `ShipmentService.RegisterEventAsync` performs exact replay matching and creates the tracking
  event and alert atomically. `ShipmentService.DeliverAsync` resolves the associated open alert in the same
  transaction as the existing delivery lifecycle changes. A filtered unique index on
  `DelayAlerts.TransportOrderId` for `Status = 'Open'` enforces one open alert per order. The alert links to its
  transport order, shipment and source event. A `ShipmentDelayed` request without a timestamp is rejected as
  ordinary field validation (400, no `ruleId`).
- **Result:** New `ShipmentDelayed` events return 201; exact replays return 200 with the existing event DTO.
  Neither success response carries a `ruleId`.
- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `ShipmentServiceTests.AddEvent_ShipmentDelayed_CreatesLinkedOpenAlert`,
    `ShipmentServiceTests.AddEvent_IdenticalDelayEvent_DoesNotCreateDuplicateAlert`,
    `ShipmentServiceTests.AddEvent_AnotherDelayWhileOpen_DoesNotCreateSecondAlert`,
    `ShipmentServiceTests.AddEvent_ShipmentDelayed_UsesFallbackForBlankDescription`,
    `ShipmentServiceTests.AddEvent_ShipmentDelayedWithoutTimestamp_IsRejected`,
    `ShipmentServiceTests.DelayAlerts_UniqueOpenOrderIndex_RejectsSecondOpenAndAllowsResolved`,
    `ShipmentServiceTests.MarkDelivered_OpenAlert_ResolvesAlert`.
  - Integration (`tests/Tms.IntegrationTests`): `TransportDelayAlertTests.PostDelayEvent_NewEvent_Returns201AndPersistsLinkedAlert`,
    `TransportDelayAlertTests.PostDelayEvent_IdenticalReplay_Returns200WithoutDuplicateAlert`,
    `TransportDelayAlertTests.PostDelayEvent_AnotherDelayWhileOpen_PersistsEventAndKeepsOriginalAlert`,
    `TransportDelayAlertTests.DeliverShipment_OpenAlert_ResolvesAlert`,
    `TransportDelayAlertTests.PostDelayEvent_MissingTimestamp_Returns400`,
    `TransportDelayAlertTests.PostEvent_UnknownShipment_Returns404`,
    `TransportDelayAlertTests.PostEvent_ShipmentNotInTransit_Returns409Lifecycle`.

---

## Lifecycle (`LIFECYCLE`)

Any status transition not listed in [transport-lifecycle.md](transport-lifecycle.md) throws
`InvalidStatusTransitionException` → 409, `ruleId: LIFECYCLE`. Editing an order (`PUT`) is allowed only in `Draft`.
Status checks that have their own rule (BR-001, BR-004, BR-005, BR-006) report that rule id.

- **Tests:**
  - Unit (`tests/Tms.UnitTests`): `TransportOrderLifecycleTests.Transition_Forbidden_ThrowsInvalidStatusTransitionAndKeepsStatus`,
    `TransportOrderLifecycleTests.TransitionTable_CoversEveryStatusAndOperation`, `TransportOrderServiceTests.Update_NonDraftOrder_ThrowsLifecycle`,
    `ShipmentServiceTests.Deliver_AlreadyDelivered_ThrowsInvalidTransition`.
  - Integration (`tests/Tms.IntegrationTests`): `ErrorHandlingTests.ApproveTwice_Returns409Lifecycle`,
    `ErrorHandlingTests.UpdateNonDraftOrder_Returns409Lifecycle`, `ErrorHandlingTests.AddTrackingEvent_ToDeliveredShipment_Returns409Lifecycle`.

## Vehicle manual updates

`PUT /api/vehicles/{id}` may set status only to `Available`, `Maintenance` or `OutOfService` (`Reserved`/`InTransit`
are system-managed). The implemented checks run in this order, after the 404 check and field validation:

| Situation | Result |
|---|---|
| Duplicate `registrationNumber` (compared after trimming and upper-casing) | 400, field error on `registrationNumber`, no `ruleId` |
| Requested status `Reserved` or `InTransit` (different from the current status) | 400, field error on `status`, no `ruleId` |
| Status change to `Maintenance`/`OutOfService` while the vehicle is `Reserved`/`InTransit` or has an active reservation | 409 `BR-010` |
| Any other status change of a `Reserved`/`InTransit` vehicle (e.g. back to `Available`) | 409 `LIFECYCLE` |
| `maxCapacityKg` below the cargo weight of an actively reserved order | 409 `BR-002` |

The only free manual transitions are therefore `Available` ↔ `Maintenance` ↔ `OutOfService`, and only for a vehicle
without commitments.

Tests: `VehicleServiceTests.Update_ToSystemManagedStatus_ThrowsValidation` (400), plus the BR-002/BR-010 vehicle-update
tests listed above, `ErrorHandlingTests.CreateVehicle_DuplicateRegistrationNumber_Returns400` (duplicate on create) and
`ErrorHandlingTests.UpdateReservedVehicle_ToMaintenance_Returns409BR010_AndKeepsStatus`. The duplicate-registration check
on update and the vehicle-update `LIFECYCLE` row have no dedicated automated test yet.

## Money and rounding

- `Math.Round(x, 2, MidpointRounding.AwayFromZero)` for all money values.
- `BaseCost = round(DistanceKm × RatePerKm)`; each additional charge amount rounded to 2 dp;
  `AdditionalChargesTotal = Σ charges`; `TotalCost = BaseCost + AdditionalChargesTotal`.
- `RatePerKm` comes from the request or, if omitted, from the `FreightRate` of the assigned vehicle's type.
- Currency is always `PLN`.
- Example: 412.5 km × 3.85 PLN/km = 1 588.125 → `BaseCost` 1 588.13; charges 150.00 + 49.995 → 150.00 + 50.00;
  `TotalCost` = 1 788.13 PLN.
- EF Core's SQLite provider cannot `SUM`/`ORDER BY` decimals server-side — decimal aggregation is done in memory.

# Open questions

These questions need a product/domain or test-contract decision; the current tests and implementation do not settle the intended policy.

## 1. Duplicate-settlement contract

**Resolved (TMS-LEGACY-004):** a repeated settlement request returns `409` with `ruleId: SINGLE_SETTLEMENT`; the database enforces one settlement per order through a unique index. See [DEF-001](suspected-defects.md#def-001-settlement-uniqueness-not-enforced-by-initial-migration).

## 2. Tracking timestamp policy

May a user-supplied tracking timestamp be earlier than an existing event or later than the current time, or should the API reject either case? The service normalizes and stores a supplied timestamp without a chronology/future-time check, then reads events ordered by timestamp (`src/Tms.Core/Services/ShipmentService.cs:54-64,131-171`). Existing integration coverage verifies one supplied timestamp and chronological event listing, but does not define the boundary policy (`tests/Tms.IntegrationTests/TransportOrderLifecycleTests.cs:174-205`).

## 3. Expected end-to-end test boundary

Is API-level workflow coverage sufficient, or is a browser-driven UI journey required? The full scenario is exercised through the API (`tests/Tms.IntegrationTests/EndToEndScenarioTests.cs:17-98`), while frontend coverage is component/service specs such as `frontend/src/app/features/transport-orders/order-details.spec.ts:9-78` and `frontend/src/app/core/api/api-services.spec.ts:22-153`; no browser-driven test appears in the current frontend spec inventory.

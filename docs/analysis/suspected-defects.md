# Suspected defects

## DEF-001 — Settlement uniqueness is not enforced by the initial migration

| Field | Assessment |
|---|---|
| Status | **Resolved** (TMS-LEGACY-004). |
| Affected rule/workflow | `SINGLE_SETTLEMENT`; settlement creation |
| Expected behavior | An order has at most one settlement. A delivered order is settled once; a later request returns `409` with `ruleId: SINGLE_SETTLEMENT` and leaves the existing settlement and the `Settled` status unchanged. |
| Root cause | Three combined gaps: (1) `SettlementService.CreateAsync` loaded the order with `AsNoTracking()`, so `MarkSettled` changed a detached entity and the order stayed `Delivered` in the database; (2) the query did not include `Settlement`, so the explicit `SINGLE_SETTLEMENT` check never fired; (3) `InitialCreate` created `IX_Settlements_TransportOrderId` without `unique: true`, although the EF model declares it unique. A sequential retry therefore passed every check and inserted a second settlement. |
| Fix | The service loads the order tracked with `Include(o => o.Settlement)` (`src/Tms.Core/Services/SettlementService.cs:45-60`), so `Settled` is persisted and a repeat is rejected with `SINGLE_SETTLEMENT`. Migration `MakeSettlementTransportOrderIdUnique` recreates the index as unique (`src/Tms.Infrastructure/Migrations/20261206174034_MakeSettlementTransportOrderIdUnique.cs`); `PersistenceGuard` translates a racing duplicate to `SINGLE_SETTLEMENT` (`src/Tms.Core/Services/PersistenceGuard.cs:51-56`). Databases that already contain duplicate settlements must be cleaned up before the migration can apply. |
| Regression tests | `tests/Tms.UnitTests/Services/SettlementServiceTests.cs` (`Create_OrderAlreadySettled_ThrowsAndKeepsExistingSettlement`); `tests/Tms.IntegrationTests/TransportOrderLifecycleTests.cs` (`CreateSettlement_OrderAlreadySettled_Returns409AndKeepsExistingSettlement`, persisted `Settled` status); `tests/Tms.IntegrationTests/DatabaseConstraintTests.cs` (unique flag, `InsertingSecondSettlementForOrder_IsRejectedByUniqueIndex`). |
| Remaining gap | No test issues truly concurrent API settlement requests; the unique index is the guarantee for that case. |

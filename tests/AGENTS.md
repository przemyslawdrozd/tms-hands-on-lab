Also follow the root AGENTS.md.
xUnit only (implicit `Xunit` usings). Do not add mocking, assertion or other test packages.

## Unit tests (`tests/Tms.UnitTests`)

- Pure domain tests go in `Domain/`, service tests in `Services/`.
- Derive service tests from `TestSupport/ServiceTestBase`. It provides `Db` (`SqliteTestDatabase`), `Clock`
  (`FixedTimeProvider`, starts at `TestData.Now`), `Now`, the factories `OrderService()`, `AssignmentService()`,
  `ShipmentService()`, `SettlementService()`, `VehicleService()`, `Query()` and `AssignAsync(orderId, vehicleId)`.
- Every factory call and `Query()` creates a fresh `DbContext`; assert persisted state through `Query()`. Use
  `Clock.Advance(...)` for time, never `DateTime.Now`/`UtcNow`.
- The database is real in-memory SQLite with all migrations and the BR-003 overlap triggers, not the EF in-memory
  provider.
- Build data with `TestData` (`Vehicle`, `Order`, `OrderRequest`, `VehicleRequest`, `UpdateRequest`, `Now`, `Pickup`,
  `Delivery`), overriding only what matters. Persist with `Db.SeedAsync(...)`.

## Integration tests (`tests/Tms.IntegrationTests`)

- Use `IClassFixture<SeededTmsApiFactory>` (deterministic seed) or `IClassFixture<EmptyTmsApiFactory>` (migrated, no
  data). Each factory runs the real API on its own unique SQLite file under `bin/.../TestDatabases`, deleted on
  dispose. Never use `src/Tms.Api/App_Data/tms-lab.db`.
- Drive the API with `Infrastructure/TmsApiClient` (typed helpers and `*RawAsync` variants for error responses). Use
  `TmsApiClient.PlanningBase` for planned dates so new data stays clear of the seeded periods.
- Assert errors with `ProblemAssert.HasProblemAsync(response, status, ruleId)` (media type, `status`, `title`,
  `traceId`, `instance`, `ruleId`; `null` asserts no `ruleId`) and
  `ProblemAssert.HasValidationProblemAsync(response, ruleId, fields...)` (400 with camelCase `errors` keys).
- A seeded fixture is shared by the whole class: create new rows instead of mutating seeded ones. Use
  `factory.CreateDbContext()` to check what was really persisted.

## Naming and traits

- Name tests `Method_Condition_Result` and append `_BR00x` when the rule is not already in the result, for example
  `AssignVehicle_OrderNotApproved_ThrowsBR001`, `AssignVehicle_CargoEqualToCapacity_Succeeds_BR002` and
  `CreateOrder_DeliveryNotAfterPickup_Returns400BR008`. Tag unit rule tests with `[Trait("Rule", "BR-00x")]`.
- Assert the exception type and `RuleId` for 409 rules, `ruleId` plus field keys for 400, and HTTP status plus
  `ruleId` at integration level.
- Cover boundaries: equal capacity (BR-002), touching intervals (BR-003), one tick after pickup (BR-008), `0` and
  negative values (BR-009).

## Coverage and commands

- Every new or changed business rule needs a unit test and an integration test for the HTTP contract.
- `docs/domain/business-rules.md` lists test names per rule; update it when you add, rename or remove a test.

```powershell
dotnet test Tms.slnx
dotnet test tests/Tms.UnitTests/Tms.UnitTests.csproj --filter "FullyQualifiedName~VehicleAssignmentServiceTests"
dotnet test tests/Tms.IntegrationTests/Tms.IntegrationTests.csproj --filter "FullyQualifiedName~ErrorHandlingTests"
.\scripts\run-tests.ps1 -BackendOnly
```

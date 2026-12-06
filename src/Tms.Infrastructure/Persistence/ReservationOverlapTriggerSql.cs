namespace Tms.Infrastructure.Persistence;

/// <summary>
/// DB-level guarantee: SQLite triggers aborting any insert/update that would create two overlapping
/// Active reservations for the same vehicle. Intervals are half-open [StartsAt, EndsAt), so touching boundaries
/// are allowed. Timestamps are stored as ISO-like TEXT and therefore compare correctly as strings.
/// </summary>
public static class ReservationOverlapTriggerSql
{
    public const string ErrorMessage = "NO_OVERLAPPING_RESERVATIONS: vehicle already has an overlapping active reservation";

    public const string CreateInsertTrigger = $"""
        CREATE TRIGGER IF NOT EXISTS "TR_VehicleReservations_PreventOverlap_Insert"
        BEFORE INSERT ON "VehicleReservations"
        FOR EACH ROW
        WHEN NEW."Status" = 'Active'
        BEGIN
            SELECT RAISE(ABORT, '{ErrorMessage}')
            WHERE EXISTS (
                SELECT 1 FROM "VehicleReservations" AS r
                WHERE r."VehicleId" = NEW."VehicleId"
                  AND r."Status" = 'Active'
                  AND r."StartsAt" < NEW."EndsAt"
                  AND NEW."StartsAt" < r."EndsAt");
        END;
        """;

    public const string CreateUpdateTrigger = $"""
        CREATE TRIGGER IF NOT EXISTS "TR_VehicleReservations_PreventOverlap_Update"
        BEFORE UPDATE OF "Status", "StartsAt", "EndsAt", "VehicleId" ON "VehicleReservations"
        FOR EACH ROW
        WHEN NEW."Status" = 'Active'
        BEGIN
            SELECT RAISE(ABORT, '{ErrorMessage}')
            WHERE EXISTS (
                SELECT 1 FROM "VehicleReservations" AS r
                WHERE r."VehicleId" = NEW."VehicleId"
                  AND r."Id" <> NEW."Id"
                  AND r."Status" = 'Active'
                  AND r."StartsAt" < NEW."EndsAt"
                  AND NEW."StartsAt" < r."EndsAt");
        END;
        """;

    public const string DropInsertTrigger = """DROP TRIGGER IF EXISTS "TR_VehicleReservations_PreventOverlap_Insert";""";

    public const string DropUpdateTrigger = """DROP TRIGGER IF EXISTS "TR_VehicleReservations_PreventOverlap_Update";""";
}

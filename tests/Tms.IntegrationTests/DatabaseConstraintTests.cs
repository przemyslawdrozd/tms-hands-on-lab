using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Tms.Core;
using Tms.Core.Enums;
using Tms.Core.Models;
using Tms.Core.Services;
using Tms.Infrastructure.Persistence;
using Tms.IntegrationTests.Infrastructure;

namespace Tms.IntegrationTests;

/// <summary>
/// Database-level guarantees created by the real migration (bypassing the services): the BR-003 overlap trigger and
/// the BR-007 unique index. Database: <b>empty</b> (migrated, no seed); rows are inserted directly via DbContext.
/// </summary>
public sealed class DatabaseConstraintTests(EmptyTmsApiFactory factory) : IClassFixture<EmptyTmsApiFactory>
{
    private static readonly DateTime Start = new(2027, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime End = Start.AddDays(2);

    [Fact]
    public async Task Migration_IsApplied_WithTriggersAndUniqueIndexes()
    {
        await using var db = factory.CreateDbContext();

        Assert.Contains(await db.Database.GetAppliedMigrationsAsync(), m => m.EndsWith("_InitialCreate", StringComparison.Ordinal));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());

        var objects = await db.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type IN ('trigger', 'index')")
            .ToListAsync();
        Assert.Contains("TR_VehicleReservations_PreventOverlap_Insert", objects);
        Assert.Contains("TR_VehicleReservations_PreventOverlap_Update", objects);
        Assert.Contains("IX_Settlements_TransportOrderId", objects);

        var uniqueIndexes = await db.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type = 'index' AND sql LIKE 'CREATE UNIQUE INDEX%'")
            .ToListAsync();
        Assert.Contains("IX_Settlements_TransportOrderId", uniqueIndexes);
        Assert.Contains("IX_TransportOrders_OrderNumber", uniqueIndexes);
        Assert.Contains("IX_Vehicles_RegistrationNumber", uniqueIndexes);
    }

    [Fact]
    public async Task InsertingOverlappingActiveReservation_IsRejectedByTrigger()
    {
        var (vehicle, orderA, orderB) = await ArrangeVehicleWithTwoOrdersAsync();
        await AddReservationAsync(vehicle.Id, orderA.Id, Start, End, ReservationStatus.Active);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() =>
            AddReservationAsync(vehicle.Id, orderB.Id, Start.AddHours(1), End.AddHours(1), ReservationStatus.Active));

        var sqlite = Assert.IsType<SqliteException>(ex.InnerException);
        Assert.Contains(ReservationOverlapTriggerSql.ErrorMessage, sqlite.Message, StringComparison.Ordinal);
        Assert.Equal(BusinessRuleIds.NoOverlappingReservations, PersistenceGuard.Translate(ex)?.RuleId);

        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.VehicleReservations.CountAsync(r => r.VehicleId == vehicle.Id));
    }

    [Fact]
    public async Task Trigger_AllowsTouchingAndInactiveReservations()
    {
        var (vehicle, orderA, orderB) = await ArrangeVehicleWithTwoOrdersAsync();
        await AddReservationAsync(vehicle.Id, orderA.Id, Start, End, ReservationStatus.Active);

        await AddReservationAsync(vehicle.Id, orderB.Id, End, End.AddDays(1), ReservationStatus.Active);
        await AddReservationAsync(vehicle.Id, orderB.Id, Start, End, ReservationStatus.Released);
        await AddReservationAsync(vehicle.Id, orderB.Id, Start, End, ReservationStatus.Completed);

        await using var db = factory.CreateDbContext();
        Assert.Equal(4, await db.VehicleReservations.CountAsync(r => r.VehicleId == vehicle.Id));
    }

    [Fact]
    public async Task ReactivatingReservationIntoOverlap_IsRejectedByUpdateTrigger()
    {
        var (vehicle, orderA, orderB) = await ArrangeVehicleWithTwoOrdersAsync();
        await AddReservationAsync(vehicle.Id, orderA.Id, Start, End, ReservationStatus.Active);
        var released = await AddReservationAsync(vehicle.Id, orderB.Id, Start, End, ReservationStatus.Released);

        await using var db = factory.CreateDbContext();
        var reservation = await db.VehicleReservations.SingleAsync(r => r.Id == released.Id);
        reservation.Status = ReservationStatus.Active;

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains(ReservationOverlapTriggerSql.ErrorMessage, ex.InnerException!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InsertingSecondSettlementForOrder_IsRejectedByUniqueIndex()
    {
        var (_, order, _) = await ArrangeVehicleWithTwoOrdersAsync();
        await AddSettlementAsync(order.Id);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => AddSettlementAsync(order.Id));

        var sqlite = Assert.IsType<SqliteException>(ex.InnerException);
        Assert.Contains("UNIQUE constraint failed: Settlements.TransportOrderId", sqlite.Message, StringComparison.Ordinal);
        Assert.Equal(BusinessRuleIds.SingleSettlement, PersistenceGuard.Translate(ex)?.RuleId);

        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.Settlements.CountAsync(s => s.TransportOrderId == order.Id));
    }

    [Fact]
    public async Task StaleVehicleVersion_ThrowsConcurrencyException()
    {
        var (vehicle, _, _) = await ArrangeVehicleWithTwoOrdersAsync();
        await using var first = factory.CreateDbContext();
        await using var second = factory.CreateDbContext();
        var a = await first.Vehicles.SingleAsync(v => v.Id == vehicle.Id);
        var b = await second.Vehicles.SingleAsync(v => v.Id == vehicle.Id);

        a.Status = VehicleStatus.Reserved;
        a.Touch(DateTime.UtcNow);
        await first.SaveChangesAsync();

        b.Status = VehicleStatus.Maintenance;
        b.Touch(DateTime.UtcNow);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    private async Task<(Vehicle Vehicle, TransportOrder OrderA, TransportOrder OrderB)> ArrangeVehicleWithTwoOrdersAsync()
    {
        var now = DateTime.UtcNow;
        await using var db = factory.CreateDbContext();
        var vehicle = new Vehicle
        {
            RegistrationNumber = TmsApiClient.NewRegistrationNumber(),
            Manufacturer = "DbTest",
            Model = "Direct",
            VehicleType = VehicleType.Van,
            MaxCapacityKg = 1500m,
            Status = VehicleStatus.Available,
            Version = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Vehicles.Add(vehicle);
        var orders = Enumerable.Range(0, 2).Select(_ => new TransportOrder
        {
            OrderNumber = "DB-" + Guid.NewGuid().ToString("N")[..12],
            CustomerName = "Direct Insert Sp. z o.o.",
            Origin = "Łódź",
            Destination = "Katowice",
            CargoDescription = "Boxes",
            CargoWeightKg = 500m,
            DistanceKm = 200m,
            PlannedPickupDate = Start,
            PlannedDeliveryDate = End,
            Status = TransportOrderStatus.Delivered,
            CreatedAt = now,
            UpdatedAt = now,
        }).ToList();
        db.TransportOrders.AddRange(orders);
        await db.SaveChangesAsync();
        return (vehicle, orders[0], orders[1]);
    }

    private async Task<VehicleReservation> AddReservationAsync(
        int vehicleId, int orderId, DateTime startsAt, DateTime endsAt, ReservationStatus status)
    {
        await using var db = factory.CreateDbContext();
        var reservation = new VehicleReservation
        {
            VehicleId = vehicleId,
            TransportOrderId = orderId,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Status = status,
            CreatedAt = DateTime.UtcNow,
            ReleasedAt = status == ReservationStatus.Released ? DateTime.UtcNow : null,
        };
        db.VehicleReservations.Add(reservation);
        await db.SaveChangesAsync();
        return reservation;
    }

    private async Task AddSettlementAsync(int orderId)
    {
        await using var db = factory.CreateDbContext();
        db.Settlements.Add(new Settlement
        {
            TransportOrderId = orderId,
            DistanceKm = 200m,
            RatePerKm = 3.2m,
            BaseCost = 640m,
            AdditionalChargesTotal = 0m,
            TotalCost = 640m,
            Currency = Settlement.DefaultCurrency,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }
}

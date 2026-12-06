using Microsoft.EntityFrameworkCore;
using Tms.Core;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.Core.Models;
using Tms.Core.Services;
using Tms.UnitTests.TestSupport;

namespace Tms.UnitTests.Services;

public class VehicleAssignmentServiceTests : ServiceTestBase
{
    [Fact]
    [Trait("Rule", "ASSIGN_ONLY_APPROVED")]
    public async Task AssignVehicle_ApprovedOrder_CreatesActiveReservationAndUpdatesStatuses()
    {
        var vehicle = TestData.Vehicle();
        var order = TestData.Order();
        await Db.SeedAsync(vehicle, order);

        var dto = await AssignAsync(order.Id, vehicle.Id);

        Assert.Equal(TransportOrderStatus.Assigned, dto.Status);
        Assert.Equal(vehicle.Id, dto.AssignedVehicleId);
        Assert.Equal(vehicle.RegistrationNumber, dto.AssignedVehicleRegistration);

        await using var q = Query();
        var reservation = Assert.Single(await q.VehicleReservations.ToListAsync());
        Assert.Equal(vehicle.Id, reservation.VehicleId);
        Assert.Equal(order.Id, reservation.TransportOrderId);
        Assert.Equal(ReservationStatus.Active, reservation.Status);
        Assert.Equal(order.PlannedPickupDate, reservation.StartsAt);
        Assert.Equal(order.PlannedDeliveryDate, reservation.EndsAt);
        Assert.Equal(Now, reservation.CreatedAt);
        Assert.Null(reservation.ReleasedAt);

        var savedVehicle = await q.Vehicles.SingleAsync();
        Assert.Equal(VehicleStatus.Reserved, savedVehicle.Status);
        Assert.Equal(2, savedVehicle.Version);

        var savedOrder = await q.TransportOrders.SingleAsync();
        Assert.Equal(TransportOrderStatus.Assigned, savedOrder.Status);
        Assert.Equal(Now, savedOrder.UpdatedAt);
    }

    [Theory]
    [Trait("Rule", "ASSIGN_ONLY_APPROVED")]
    [InlineData(TransportOrderStatus.Draft)]
    [InlineData(TransportOrderStatus.Assigned)]
    [InlineData(TransportOrderStatus.InTransit)]
    [InlineData(TransportOrderStatus.Delivered)]
    [InlineData(TransportOrderStatus.Settled)]
    [InlineData(TransportOrderStatus.Cancelled)]
    public async Task AssignVehicle_OrderNotApproved_Throws(TransportOrderStatus status)
    {
        var vehicle = TestData.Vehicle();
        var order = TestData.Order(status);
        await Db.SeedAsync(vehicle, order);

        var ex = await Assert.ThrowsAsync<InvalidStatusTransitionException>(() => AssignAsync(order.Id, vehicle.Id));

        Assert.Equal(BusinessRuleIds.AssignOnlyApproved, ex.RuleId);
        await AssertNothingAssigned(status);
    }

    [Fact]
    [Trait("Rule", "VEHICLE_CAPACITY")]
    public async Task AssignVehicle_CargoExceedsCapacity_Throws()
    {
        var vehicle = TestData.Vehicle(maxCapacityKg: 3_500m);
        var order = TestData.Order(cargoWeightKg: 3_500.01m);
        await Db.SeedAsync(vehicle, order);

        var ex = await Assert.ThrowsAsync<BusinessRuleViolationException>(() => AssignAsync(order.Id, vehicle.Id));

        Assert.Equal(BusinessRuleIds.VehicleCapacity, ex.RuleId);
        await AssertNothingAssigned(TransportOrderStatus.Approved);
    }

    [Fact]
    [Trait("Rule", "VEHICLE_CAPACITY")]
    public async Task AssignVehicle_CargoEqualToCapacity_Succeeds()
    {
        var vehicle = TestData.Vehicle(maxCapacityKg: 3_500m);
        var order = TestData.Order(cargoWeightKg: 3_500m);
        await Db.SeedAsync(vehicle, order);

        var dto = await AssignAsync(order.Id, vehicle.Id);

        Assert.Equal(TransportOrderStatus.Assigned, dto.Status);
    }

    [Theory]
    [Trait("Rule", "NO_OVERLAPPING_RESERVATIONS")]
    [InlineData(-12, 12)] // overlaps the start of the existing reservation
    [InlineData(12, 72)]  // overlaps the end
    [InlineData(6, 30)]   // fully inside
    [InlineData(-24, 72)] // fully contains
    [InlineData(0, 48)]   // identical
    public async Task AssignVehicle_OverlappingActiveReservation_Throws(int startOffsetHours, int endOffsetHours)
    {
        var vehicle = TestData.Vehicle();
        var first = TestData.Order(); // [Pickup, Pickup + 48h)
        var second = TestData.Order(
            pickup: TestData.Pickup.AddHours(startOffsetHours),
            delivery: TestData.Pickup.AddHours(endOffsetHours));
        await Db.SeedAsync(vehicle, first, second);
        await AssignAsync(first.Id, vehicle.Id);

        var ex = await Assert.ThrowsAsync<BusinessRuleViolationException>(() => AssignAsync(second.Id, vehicle.Id));

        Assert.Equal(BusinessRuleIds.NoOverlappingReservations, ex.RuleId);
        await using var q = Query();
        Assert.Equal(1, await q.VehicleReservations.CountAsync());
        Assert.Equal(TransportOrderStatus.Approved, (await q.TransportOrders.SingleAsync(o => o.Id == second.Id)).Status);
    }

    [Theory]
    [Trait("Rule", "NO_OVERLAPPING_RESERVATIONS")]
    [InlineData(48, 96)]   // new.start == existing.end
    [InlineData(-48, 0)]   // new.end == existing.start
    public async Task AssignVehicle_TouchingBoundaries_IsAllowed(int startOffsetHours, int endOffsetHours)
    {
        var vehicle = TestData.Vehicle();
        var first = TestData.Order();
        var second = TestData.Order(
            pickup: TestData.Pickup.AddHours(startOffsetHours),
            delivery: TestData.Pickup.AddHours(endOffsetHours));
        await Db.SeedAsync(vehicle, first, second);
        await AssignAsync(first.Id, vehicle.Id);

        var dto = await AssignAsync(second.Id, vehicle.Id);

        Assert.Equal(TransportOrderStatus.Assigned, dto.Status);
        await using var q = Query();
        Assert.Equal(2, await q.VehicleReservations.CountAsync(r => r.Status == ReservationStatus.Active));
        var saved = await q.Vehicles.SingleAsync();
        Assert.Equal(VehicleStatus.Reserved, saved.Status);
        Assert.Equal(3, saved.Version);
    }

    [Fact]
    [Trait("Rule", "NO_OVERLAPPING_RESERVATIONS")]
    public async Task AssignVehicle_OverlapWithReleasedReservation_IsAllowed()
    {
        var vehicle = TestData.Vehicle();
        var cancelled = TestData.Order();
        var second = TestData.Order();
        await Db.SeedAsync(vehicle, cancelled, second);
        await AssignAsync(cancelled.Id, vehicle.Id);
        await OrderService().CancelAsync(cancelled.Id, null);

        var dto = await AssignAsync(second.Id, vehicle.Id);

        Assert.Equal(TransportOrderStatus.Assigned, dto.Status);
    }

    [Fact]
    [Trait("Rule", "NO_OVERLAPPING_RESERVATIONS")]
    public async Task DatabaseTrigger_RejectsOverlappingActiveReservationInsert()
    {
        var vehicle = TestData.Vehicle();
        var a = TestData.Order();
        var b = TestData.Order();
        await Db.SeedAsync(vehicle, a, b);
        await Db.SeedAsync(Reservation(vehicle.Id, a.Id, TestData.Pickup, TestData.Delivery));

        await using var context = Db.CreateContext();
        context.VehicleReservations.Add(Reservation(vehicle.Id, b.Id, TestData.Pickup.AddHours(1), TestData.Delivery.AddHours(1)));

        var ex = await Assert.ThrowsAsync<BusinessRuleViolationException>(() => PersistenceGuard.SaveAsync(context, default));
        Assert.Equal(BusinessRuleIds.NoOverlappingReservations, ex.RuleId);
    }

    [Fact]
    [Trait("Rule", "NO_OVERLAPPING_RESERVATIONS")]
    public async Task DatabaseTrigger_AllowsTouchingReservationInsert()
    {
        var vehicle = TestData.Vehicle();
        var a = TestData.Order();
        var b = TestData.Order();
        await Db.SeedAsync(vehicle, a, b);
        await Db.SeedAsync(Reservation(vehicle.Id, a.Id, TestData.Pickup, TestData.Delivery));

        await Db.SeedAsync(Reservation(vehicle.Id, b.Id, TestData.Delivery, TestData.Delivery.AddDays(1)));

        await using var q = Query();
        Assert.Equal(2, await q.VehicleReservations.CountAsync());
    }

    [Fact]
    [Trait("Rule", "NO_OVERLAPPING_RESERVATIONS")]
    public async Task ConcurrentVehicleModification_IsRejectedByVersionToken()
    {
        var vehicle = TestData.Vehicle();
        await Db.SeedAsync(vehicle);
        await using var first = Db.CreateContext();
        await using var second = Db.CreateContext();
        var v1 = await first.Vehicles.SingleAsync();
        var v2 = await second.Vehicles.SingleAsync();

        v1.Touch(Now);
        await PersistenceGuard.SaveAsync(first, default);
        v2.Touch(Now);

        var ex = await Assert.ThrowsAsync<BusinessRuleViolationException>(() => PersistenceGuard.SaveAsync(second, default));
        Assert.Equal(BusinessRuleIds.NoOverlappingReservations, ex.RuleId);
        Assert.IsType<DbUpdateConcurrencyException>(ex.InnerException);
    }

    [Theory]
    [Trait("Rule", "VEHICLE_NOT_IN_SERVICE")]
    [InlineData(VehicleStatus.Maintenance)]
    [InlineData(VehicleStatus.OutOfService)]
    public async Task AssignVehicle_VehicleNotInService_Throws(VehicleStatus status)
    {
        var vehicle = TestData.Vehicle(status);
        var order = TestData.Order();
        await Db.SeedAsync(vehicle, order);

        var ex = await Assert.ThrowsAsync<BusinessRuleViolationException>(() => AssignAsync(order.Id, vehicle.Id));

        Assert.Equal(BusinessRuleIds.VehicleNotInService, ex.RuleId);
        await AssertNothingAssigned(TransportOrderStatus.Approved);
        await using var q = Query();
        Assert.Equal(status, (await q.Vehicles.SingleAsync()).Status);
    }

    [Fact]
    public async Task AssignVehicle_UnknownOrderOrVehicle_ThrowsNotFound()
    {
        var vehicle = TestData.Vehicle();
        var order = TestData.Order();
        await Db.SeedAsync(vehicle, order);

        await Assert.ThrowsAsync<NotFoundException>(() => AssignAsync(999, vehicle.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => AssignAsync(order.Id, 999));
    }

    [Fact]
    [Trait("Rule", "NO_OVERLAPPING_RESERVATIONS")]
    [Trait("Rule", "VEHICLE_NOT_IN_SERVICE")]
    public async Task GetAvailableVehicles_ExcludesBusyOutOfServiceAndTooSmallVehicles()
    {
        var free = TestData.Vehicle(maxCapacityKg: 8_000m);
        var busy = TestData.Vehicle(maxCapacityKg: 8_000m);
        var maintenance = TestData.Vehicle(VehicleStatus.Maintenance, 8_000m);
        var tooSmall = TestData.Vehicle(maxCapacityKg: 1_000m);
        var touching = TestData.Vehicle(maxCapacityKg: 9_000m);
        var existing = TestData.Order();
        var touchingOrder = TestData.Order(pickup: TestData.Delivery, delivery: TestData.Delivery.AddDays(1));
        await Db.SeedAsync(free, busy, maintenance, tooSmall, touching, existing, touchingOrder);
        await AssignAsync(existing.Id, busy.Id);
        await AssignAsync(touchingOrder.Id, touching.Id);

        var result = await AssignmentService().GetAvailableVehiclesAsync(TestData.Pickup, TestData.Delivery, 5_000m);

        Assert.Equal([free.Id, touching.Id], result.Select(v => v.Id));
    }

    [Theory]
    [Trait("Rule", "DELIVERY_AFTER_PICKUP")]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetAvailableVehicles_ToNotAfterFrom_Throws(int hours)
    {
        var ex = await Assert.ThrowsAsync<RequestValidationException>(() =>
            AssignmentService().GetAvailableVehiclesAsync(TestData.Pickup, TestData.Pickup.AddHours(hours), null));

        Assert.Equal(BusinessRuleIds.DeliveryAfterPickup, ex.RuleId);
    }

    private static VehicleReservation Reservation(int vehicleId, int orderId, DateTime start, DateTime end) => new()
    {
        VehicleId = vehicleId,
        TransportOrderId = orderId,
        StartsAt = start,
        EndsAt = end,
        Status = ReservationStatus.Active,
        CreatedAt = TestData.Now,
    };

    private async Task AssertNothingAssigned(TransportOrderStatus expectedOrderStatus)
    {
        await using var q = Query();
        Assert.Empty(await q.VehicleReservations.ToListAsync());
        var order = await q.TransportOrders.SingleAsync();
        Assert.Equal(expectedOrderStatus, order.Status);
        Assert.Null(order.AssignedVehicleId);
        Assert.Equal(1, (await q.Vehicles.SingleAsync()).Version);
    }
}

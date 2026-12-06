using Microsoft.EntityFrameworkCore;
using Tms.Core;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.UnitTests.TestSupport;

namespace Tms.UnitTests.Services;

public class TransportOrderServiceTests : ServiceTestBase
{
    [Fact]
    public async Task Create_ValidRequest_CreatesDraftWithGeneratedNumber()
    {
        var first = await OrderService().CreateAsync(TestData.OrderRequest());
        var second = await OrderService().CreateAsync(TestData.OrderRequest() with { CustomerName = "  Trimmed  " });

        Assert.Equal(TransportOrderStatus.Draft, first.Status);
        Assert.Equal("TO-2026-0001", first.OrderNumber);
        Assert.Equal("TO-2026-0002", second.OrderNumber);
        Assert.Equal("Trimmed", second.CustomerName);
        Assert.Equal(Now, first.CreatedAt);
    }

    [Theory]
    [Trait("Rule", "DELIVERY_AFTER_PICKUP")]
    [InlineData(0)]   // equal
    [InlineData(-1)]  // earlier
    [InlineData(-48)] // much earlier
    public async Task Create_DeliveryNotAfterPickup_Throws(int deliveryOffsetHours)
    {
        var request = TestData.OrderRequest() with
        {
            PlannedDeliveryDate = TestData.Pickup.AddHours(deliveryOffsetHours),
        };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => OrderService().CreateAsync(request));

        Assert.Equal(BusinessRuleIds.DeliveryAfterPickup, ex.RuleId);
        Assert.Contains("plannedDeliveryDate", ex.Errors.Keys);
        await using var q = Query();
        Assert.Empty(await q.TransportOrders.ToListAsync());
    }

    [Fact]
    [Trait("Rule", "DELIVERY_AFTER_PICKUP")]
    public async Task Create_DeliveryOneTickAfterPickup_IsAccepted()
    {
        var request = TestData.OrderRequest() with { PlannedDeliveryDate = TestData.Pickup.AddTicks(1) };

        var dto = await OrderService().CreateAsync(request);

        Assert.Equal(TransportOrderStatus.Draft, dto.Status);
    }

    [Fact]
    [Trait("Rule", "DELIVERY_AFTER_PICKUP")]
    public async Task Update_DeliveryBeforePickup_Throws()
    {
        var created = await OrderService().CreateAsync(TestData.OrderRequest());
        var request = TestData.OrderRequest() with { PlannedDeliveryDate = TestData.Pickup.AddMinutes(-1) };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => OrderService().UpdateAsync(created.Id, request));

        Assert.Equal(BusinessRuleIds.DeliveryAfterPickup, ex.RuleId);
    }

    [Theory]
    [Trait("Rule", "POSITIVE_VALUES")]
    [InlineData("0", "350", "cargoWeightKg")]
    [InlineData("-1", "350", "cargoWeightKg")]
    [InlineData("1000", "0", "distanceKm")]
    [InlineData("1000", "-0.01", "distanceKm")]
    public async Task Create_NonPositiveWeightOrDistance_Throws(string weight, string distance, string field)
    {
        var request = TestData.OrderRequest() with
        {
            CargoWeightKg = decimal.Parse(weight, System.Globalization.CultureInfo.InvariantCulture),
            DistanceKm = decimal.Parse(distance, System.Globalization.CultureInfo.InvariantCulture),
        };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => OrderService().CreateAsync(request));

        Assert.Equal(BusinessRuleIds.PositiveValues, ex.RuleId);
        Assert.Equal([field], ex.Errors.Keys);
    }

    [Fact]
    [Trait("Rule", "POSITIVE_VALUES")]
    public async Task Update_NonPositiveWeight_Throws()
    {
        var created = await OrderService().CreateAsync(TestData.OrderRequest());

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() =>
            OrderService().UpdateAsync(created.Id, TestData.OrderRequest() with { CargoWeightKg = 0m }));

        Assert.Equal(BusinessRuleIds.PositiveValues, ex.RuleId);
    }

    [Fact]
    public async Task Update_NonDraftOrder_ThrowsLifecycle()
    {
        var order = TestData.Order(TransportOrderStatus.Approved);
        await Db.SeedAsync(order);

        var ex = await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            OrderService().UpdateAsync(order.Id, TestData.OrderRequest()));

        Assert.Equal(BusinessRuleIds.Lifecycle, ex.RuleId);
    }

    [Fact]
    public async Task Approve_DraftOrder_BecomesApproved_AndSecondApproveFails()
    {
        var created = await OrderService().CreateAsync(TestData.OrderRequest());

        var approved = await OrderService().ApproveAsync(created.Id);

        Assert.Equal(TransportOrderStatus.Approved, approved.Status);
        await Assert.ThrowsAsync<InvalidStatusTransitionException>(() => OrderService().ApproveAsync(created.Id));
    }

    [Theory]
    [Trait("Rule", "CANCELLATION_RESTRICTED")]
    [InlineData(TransportOrderStatus.Draft)]
    [InlineData(TransportOrderStatus.Approved)]
    public async Task Cancel_OrderWithoutReservation_BecomesCancelled(TransportOrderStatus status)
    {
        var order = TestData.Order(status);
        await Db.SeedAsync(order);

        var dto = await OrderService().CancelAsync(order.Id, new CancelTransportOrderRequest { Reason = " Customer withdrew " });

        Assert.Equal(TransportOrderStatus.Cancelled, dto.Status);
        Assert.Equal("Customer withdrew", dto.CancellationReason);
        Assert.Equal(Now, dto.UpdatedAt);
    }

    [Fact]
    [Trait("Rule", "CANCELLATION_RESTRICTED")]
    public async Task Cancel_AssignedOrder_ReleasesReservationAndVehicleBecomesAvailable()
    {
        var vehicle = TestData.Vehicle();
        var order = TestData.Order();
        await Db.SeedAsync(vehicle, order);
        await AssignAsync(order.Id, vehicle.Id);
        Clock.Advance(TimeSpan.FromHours(3));

        var dto = await OrderService().CancelAsync(order.Id, null);

        Assert.Equal(TransportOrderStatus.Cancelled, dto.Status);
        await using var q = Query();
        var reservation = await q.VehicleReservations.SingleAsync();
        Assert.Equal(ReservationStatus.Released, reservation.Status);
        Assert.Equal(Now, reservation.ReleasedAt);
        var savedVehicle = await q.Vehicles.SingleAsync();
        Assert.Equal(VehicleStatus.Available, savedVehicle.Status);
        Assert.Equal(3, savedVehicle.Version);
    }

    [Fact]
    [Trait("Rule", "CANCELLATION_RESTRICTED")]
    public async Task Cancel_AssignedOrder_VehicleWithOtherReservation_StaysReserved()
    {
        var vehicle = TestData.Vehicle();
        var cancelled = TestData.Order();
        var other = TestData.Order(pickup: TestData.Delivery, delivery: TestData.Delivery.AddDays(1));
        await Db.SeedAsync(vehicle, cancelled, other);
        await AssignAsync(cancelled.Id, vehicle.Id);
        await AssignAsync(other.Id, vehicle.Id);

        await OrderService().CancelAsync(cancelled.Id, null);

        await using var q = Query();
        Assert.Equal(VehicleStatus.Reserved, (await q.Vehicles.SingleAsync()).Status);
        Assert.Equal(ReservationStatus.Active, (await q.VehicleReservations.SingleAsync(r => r.TransportOrderId == other.Id)).Status);
        Assert.Equal(ReservationStatus.Released, (await q.VehicleReservations.SingleAsync(r => r.TransportOrderId == cancelled.Id)).Status);
    }

    [Theory]
    [Trait("Rule", "CANCELLATION_RESTRICTED")]
    [InlineData(TransportOrderStatus.InTransit)]
    [InlineData(TransportOrderStatus.Delivered)]
    [InlineData(TransportOrderStatus.Settled)]
    [InlineData(TransportOrderStatus.Cancelled)]
    public async Task Cancel_InTransitDeliveredSettledOrCancelled_Throws(TransportOrderStatus status)
    {
        var order = TestData.Order(status);
        await Db.SeedAsync(order);

        var ex = await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            OrderService().CancelAsync(order.Id, new CancelTransportOrderRequest { Reason = "late" }));

        Assert.Equal(BusinessRuleIds.CancellationRestricted, ex.RuleId);
        await using var q = Query();
        var saved = await q.TransportOrders.SingleAsync();
        Assert.Equal(status, saved.Status);
        Assert.Null(saved.CancellationReason);
    }

    [Fact]
    [Trait("Rule", "CANCELLATION_RESTRICTED")]
    public async Task Cancel_InTransitOrder_KeepsReservationAndShipment()
    {
        var vehicle = TestData.Vehicle();
        var order = TestData.Order();
        await Db.SeedAsync(vehicle, order);
        await AssignAsync(order.Id, vehicle.Id);
        await ShipmentService().StartShipmentAsync(order.Id);

        var ex = await Assert.ThrowsAsync<InvalidStatusTransitionException>(() => OrderService().CancelAsync(order.Id, null));

        Assert.Equal(BusinessRuleIds.CancellationRestricted, ex.RuleId);
        await using var q = Query();
        Assert.Equal(ReservationStatus.Active, (await q.VehicleReservations.SingleAsync()).Status);
        Assert.Equal(VehicleStatus.InTransit, (await q.Vehicles.SingleAsync()).Status);
    }

    [Fact]
    public async Task UnknownOrder_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => OrderService().GetByIdAsync(404));
        await Assert.ThrowsAsync<NotFoundException>(() => OrderService().CancelAsync(404, null));
    }
}

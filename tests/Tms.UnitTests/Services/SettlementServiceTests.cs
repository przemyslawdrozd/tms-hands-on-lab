using Microsoft.EntityFrameworkCore;
using Tms.Core;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.Core.Models;
using Tms.Core.Services;
using Tms.UnitTests.TestSupport;

namespace Tms.UnitTests.Services;

public class SettlementServiceTests : ServiceTestBase
{
    [Fact]
    public async Task Create_ExplicitRate_CalculatesCostsWithAwayFromZeroRounding()
    {
        // 0.5 km × 24.13 = 12.065 → 12.07 (banker's rounding would give 12.06)
        var order = await DeliveredOrderAsync(distanceKm: 0.5m);
        var request = new CreateSettlementRequest
        {
            RatePerKm = 24.13m,
            AdditionalCharges =
            [
                Charge(" Tolls ", 10.005m), // → 10.01
                Charge("Waiting time", 5.125m), // → 5.13
            ],
        };

        var dto = await SettlementService().CreateAsync(order.Id, request);

        Assert.Equal(0.5m, dto.DistanceKm);
        Assert.Equal(24.13m, dto.RatePerKm);
        Assert.Equal(12.07m, dto.BaseCost);
        Assert.Equal(15.14m, dto.AdditionalChargesTotal);
        Assert.Equal(27.21m, dto.TotalCost);
        Assert.Equal("PLN", dto.Currency);
        Assert.Equal(Now, dto.CreatedAt);
        Assert.Equal([("Tolls", 10.01m), ("Waiting time", 5.13m)], dto.AdditionalCharges.Select(c => (c.Description, c.Amount)));

        await using var q = Query();
        var saved = await q.Settlements.Include(s => s.AdditionalCharges).SingleAsync();
        Assert.Equal(27.21m, saved.TotalCost);
        Assert.Equal(2, saved.AdditionalCharges.Count);
    }

    [Fact]
    public async Task Create_WithoutRate_UsesFreightRateOfAssignedVehicleType()
    {
        await Db.SeedAsync(
            new FreightRate { VehicleType = VehicleType.Van, RatePerKm = 2.10m },
            new FreightRate { VehicleType = VehicleType.HeavyTruck, RatePerKm = 4.35m });
        var order = await DeliveredOrderAsync(distanceKm: 351.5m);

        var dto = await SettlementService().CreateAsync(order.Id, new CreateSettlementRequest());

        Assert.Equal(4.35m, dto.RatePerKm);
        Assert.Equal(1529.03m, dto.BaseCost); // 1529.025 → 1529.03
        Assert.Equal(0m, dto.AdditionalChargesTotal);
        Assert.Equal(1529.03m, dto.TotalCost);
        Assert.Empty(dto.AdditionalCharges);
    }

    [Fact]
    public async Task Create_WithoutRateAndNoFreightRate_ThrowsValidation()
    {
        var order = await DeliveredOrderAsync();

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() =>
            SettlementService().CreateAsync(order.Id, new CreateSettlementRequest()));

        Assert.Contains("ratePerKm", ex.Errors.Keys);
    }

    [Theory]
    [Trait("Rule", "SETTLE_ONLY_DELIVERED")]
    [InlineData(TransportOrderStatus.Draft)]
    [InlineData(TransportOrderStatus.Approved)]
    [InlineData(TransportOrderStatus.Assigned)]
    [InlineData(TransportOrderStatus.InTransit)]
    [InlineData(TransportOrderStatus.Cancelled)]
    public async Task Create_OrderNotDelivered_Throws(TransportOrderStatus status)
    {
        var order = TestData.Order(status);
        await Db.SeedAsync(order);

        var ex = await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            SettlementService().CreateAsync(order.Id, new CreateSettlementRequest { RatePerKm = 4m }));

        Assert.Equal(BusinessRuleIds.SettleOnlyDelivered, ex.RuleId);
        await using var q = Query();
        Assert.Empty(await q.Settlements.ToListAsync());
        Assert.Equal(status, (await q.TransportOrders.SingleAsync()).Status);
    }

    [Theory]
    [Trait("Rule", "POSITIVE_VALUES")]
    [InlineData("0")]
    [InlineData("-4.5")]
    public async Task Create_NonPositiveRate_Throws(string rate)
    {
        var order = await DeliveredOrderAsync();

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => SettlementService().CreateAsync(
            order.Id,
            new CreateSettlementRequest { RatePerKm = decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture) }));

        Assert.Equal(BusinessRuleIds.PositiveValues, ex.RuleId);
        Assert.Contains("ratePerKm", ex.Errors.Keys);
        await AssertNotSettled();
    }

    [Theory]
    [Trait("Rule", "POSITIVE_VALUES")]
    [InlineData("0")]
    [InlineData("-10")]
    [InlineData("0.004")] // rounds to 0.00
    public async Task Create_NonPositiveChargeAmount_Throws(string amount)
    {
        var order = await DeliveredOrderAsync();
        var request = new CreateSettlementRequest
        {
            RatePerKm = 4m,
            AdditionalCharges =
            [
                Charge("Tolls", 10m),
                Charge("Bad", decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)),
            ],
        };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => SettlementService().CreateAsync(order.Id, request));

        Assert.Equal(BusinessRuleIds.PositiveValues, ex.RuleId);
        Assert.Equal(["additionalCharges[1].amount"], ex.Errors.Keys);
        await AssertNotSettled();
    }

    [Fact]
    [Trait("Rule", "SINGLE_SETTLEMENT")]
    public async Task Create_OrderAlreadySettled_ThrowsAndKeepsExistingSettlement()
    {
        var order = await DeliveredOrderAsync(distanceKm: 100m);
        var first = await SettlementService().CreateAsync(order.Id, new CreateSettlementRequest { RatePerKm = 4m });
        Clock.Advance(TimeSpan.FromHours(1));

        var ex = await Assert.ThrowsAnyAsync<BusinessRuleViolationException>(() =>
            SettlementService().CreateAsync(order.Id, new CreateSettlementRequest { RatePerKm = 9m }));

        Assert.Equal(BusinessRuleIds.SingleSettlement, ex.RuleId);
        await using var q = Query();
        var saved = Assert.Single(await q.Settlements.ToListAsync());
        Assert.Equal(first.Id, saved.Id);
        Assert.Equal(400m, saved.TotalCost);
        Assert.Equal(Now.AddHours(-1), saved.CreatedAt);
        Assert.Equal(TransportOrderStatus.Settled, (await q.TransportOrders.SingleAsync()).Status);
    }

    private static CreateAdditionalChargeRequest Charge(string description, decimal amount) =>
        new() { Description = description, Amount = amount };

    /// <summary>Drives a real order through assign → start → deliver.</summary>
    private async Task<TransportOrder> DeliveredOrderAsync(decimal distanceKm = 350m)
    {
        var vehicle = TestData.Vehicle(type: VehicleType.HeavyTruck);
        var order = TestData.Order(distanceKm: distanceKm);
        await Db.SeedAsync(vehicle, order);
        await AssignAsync(order.Id, vehicle.Id);
        var shipment = await ShipmentService().StartShipmentAsync(order.Id);
        await ShipmentService().DeliverAsync(shipment.Id, null);
        return order;
    }

    private async Task AssertNotSettled()
    {
        await using var q = Query();
        Assert.Empty(await q.Settlements.ToListAsync());
        Assert.Equal(TransportOrderStatus.Delivered, (await q.TransportOrders.SingleAsync()).Status);
    }
}

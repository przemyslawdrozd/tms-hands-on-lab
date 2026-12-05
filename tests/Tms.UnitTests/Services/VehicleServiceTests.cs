using Microsoft.EntityFrameworkCore;
using Tms.Core;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.UnitTests.TestSupport;

namespace Tms.UnitTests.Services;

public class VehicleServiceTests : ServiceTestBase
{
    [Fact]
    public async Task Create_ValidRequest_CreatesAvailableVehicleWithNormalizedRegistration()
    {
        var request = TestData.VehicleRequest();

        var dto = await VehicleService().CreateAsync(request);

        Assert.Equal(request.RegistrationNumber!.Trim().ToUpperInvariant(), dto.RegistrationNumber);
        Assert.Equal(VehicleStatus.Available, dto.Status);
        Assert.Equal(Now, dto.CreatedAt);
    }

    [Theory]
    [Trait("Rule", "BR-009")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task Create_NonPositiveCapacity_ThrowsBR009(string capacity)
    {
        var request = TestData.VehicleRequest() with
        {
            MaxCapacityKg = decimal.Parse(capacity, System.Globalization.CultureInfo.InvariantCulture),
        };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => VehicleService().CreateAsync(request));

        Assert.Equal(BusinessRuleIds.PositiveValues, ex.RuleId);
        Assert.Equal(["maxCapacityKg"], ex.Errors.Keys);
    }

    [Fact]
    [Trait("Rule", "BR-009")]
    public async Task Update_NonPositiveCapacity_ThrowsBR009()
    {
        var vehicle = TestData.Vehicle();
        await Db.SeedAsync(vehicle);

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() =>
            VehicleService().UpdateAsync(vehicle.Id, TestData.UpdateRequest(vehicle) with { MaxCapacityKg = 0m }));

        Assert.Equal(BusinessRuleIds.PositiveValues, ex.RuleId);
    }

    [Fact]
    [Trait("Rule", "BR-002")]
    public async Task Update_CapacityBelowReservedCargo_ThrowsBR002()
    {
        var vehicle = TestData.Vehicle(maxCapacityKg: 10_000m);
        var order = TestData.Order(cargoWeightKg: 6_000m);
        await Db.SeedAsync(vehicle, order);
        await AssignAsync(order.Id, vehicle.Id);

        var ex = await Assert.ThrowsAsync<BusinessRuleViolationException>(() => VehicleService().UpdateAsync(
            vehicle.Id,
            TestData.UpdateRequest(vehicle) with { MaxCapacityKg = 5_999m, Status = VehicleStatus.Reserved }));

        Assert.Equal(BusinessRuleIds.VehicleCapacity, ex.RuleId);
        await using var q = Query();
        Assert.Equal(10_000m, (await q.Vehicles.SingleAsync()).MaxCapacityKg);
    }

    [Theory]
    [Trait("Rule", "BR-010")]
    [InlineData(VehicleStatus.Maintenance)]
    [InlineData(VehicleStatus.OutOfService)]
    public async Task Update_ToNotInServiceWithActiveReservation_ThrowsBR010(VehicleStatus target)
    {
        var vehicle = TestData.Vehicle();
        var order = TestData.Order();
        await Db.SeedAsync(vehicle, order);
        await AssignAsync(order.Id, vehicle.Id);

        var ex = await Assert.ThrowsAsync<BusinessRuleViolationException>(() => VehicleService().UpdateAsync(
            vehicle.Id, TestData.UpdateRequest(vehicle) with { Status = target }));

        Assert.Equal(BusinessRuleIds.VehicleNotInService, ex.RuleId);
        await using var q = Query();
        Assert.Equal(VehicleStatus.Reserved, (await q.Vehicles.SingleAsync()).Status);
    }

    [Fact]
    [Trait("Rule", "BR-010")]
    public async Task Update_AvailableToMaintenanceWithoutReservations_Succeeds_BR010()
    {
        var vehicle = TestData.Vehicle();
        await Db.SeedAsync(vehicle);

        var dto = await VehicleService().UpdateAsync(
            vehicle.Id, TestData.UpdateRequest(vehicle) with { Status = VehicleStatus.Maintenance });

        Assert.Equal(VehicleStatus.Maintenance, dto.Status);
    }

    [Theory]
    [InlineData(VehicleStatus.Reserved)]
    [InlineData(VehicleStatus.InTransit)]
    public async Task Update_ToSystemManagedStatus_ThrowsValidation(VehicleStatus target)
    {
        var vehicle = TestData.Vehicle();
        await Db.SeedAsync(vehicle);

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => VehicleService().UpdateAsync(
            vehicle.Id, TestData.UpdateRequest(vehicle) with { Status = target }));

        Assert.Contains("status", ex.Errors.Keys);
    }
}

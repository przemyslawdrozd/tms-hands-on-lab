using Tms.Core;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.Core.Models;
using Tms.UnitTests.TestSupport;

namespace Tms.UnitTests.Domain;

/// <summary>Business rules enforced directly by domain entities.</summary>
public class DomainBusinessRuleTests
{
    private static readonly DateTime Now = TestData.Now.AddHours(1);

    [Theory]
    [Trait("Rule", "BR-001")]
    [InlineData(TransportOrderStatus.Draft)]
    [InlineData(TransportOrderStatus.Assigned)]
    [InlineData(TransportOrderStatus.InTransit)]
    [InlineData(TransportOrderStatus.Cancelled)]
    public void AssignVehicle_OrderNotApproved_ThrowsBR001(TransportOrderStatus status)
    {
        var order = TestData.Order(status);

        var ex = Assert.Throws<InvalidStatusTransitionException>(() => order.AssignVehicle(TestData.Vehicle(), Now));

        Assert.Equal(BusinessRuleIds.AssignOnlyApproved, ex.RuleId);
        Assert.Null(order.AssignedVehicleId);
    }

    [Fact]
    [Trait("Rule", "BR-001")]
    public void AssignVehicle_ApprovedOrder_SetsVehicleAndAssigned_BR001()
    {
        var order = TestData.Order(TransportOrderStatus.Approved);
        var vehicle = TestData.Vehicle();
        vehicle.Id = 5;

        order.AssignVehicle(vehicle, Now);

        Assert.Equal(TransportOrderStatus.Assigned, order.Status);
        Assert.Equal(5, order.AssignedVehicleId);
        Assert.Same(vehicle, order.AssignedVehicle);
    }

    [Fact]
    [Trait("Rule", "BR-004")]
    public void StartShipment_AssignedWithoutVehicle_ThrowsBR004()
    {
        var order = TestData.Order(TransportOrderStatus.Assigned);
        order.AssignedVehicleId = null;

        var ex = Assert.Throws<InvalidStatusTransitionException>(() => order.StartShipment(Now));

        Assert.Equal(BusinessRuleIds.StartOnlyAssigned, ex.RuleId);
        Assert.Equal(TransportOrderStatus.Assigned, order.Status);
    }

    [Theory]
    [Trait("Rule", "BR-004")]
    [InlineData(TransportOrderStatus.Draft)]
    [InlineData(TransportOrderStatus.Approved)]
    [InlineData(TransportOrderStatus.InTransit)]
    [InlineData(TransportOrderStatus.Delivered)]
    public void StartShipment_WrongStatus_ThrowsBR004(TransportOrderStatus status)
    {
        var order = TestData.Order(status);
        order.AssignedVehicleId = 3;

        var ex = Assert.Throws<InvalidStatusTransitionException>(() => order.StartShipment(Now));

        Assert.Equal(BusinessRuleIds.StartOnlyAssigned, ex.RuleId);
    }

    [Theory]
    [Trait("Rule", "BR-005")]
    [InlineData(TransportOrderStatus.InTransit)]
    [InlineData(TransportOrderStatus.Delivered)]
    [InlineData(TransportOrderStatus.Settled)]
    [InlineData(TransportOrderStatus.Cancelled)]
    public void Cancel_StartedOrFinishedOrder_ThrowsBR005(TransportOrderStatus status)
    {
        var order = TestData.Order(status);

        var ex = Assert.Throws<InvalidStatusTransitionException>(() => order.Cancel("too late", Now));

        Assert.Equal(BusinessRuleIds.CancellationRestricted, ex.RuleId);
        Assert.Equal(status, order.Status);
        Assert.False(order.CanBeCancelled);
    }

    [Theory]
    [Trait("Rule", "BR-005")]
    [InlineData("  Customer withdrew  ", "Customer withdrew")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Cancel_DraftOrder_SetsCancelledAndNormalizedReason_BR005(string? reason, string? expected)
    {
        var order = TestData.Order(TransportOrderStatus.Draft);

        order.Cancel(reason, Now);

        Assert.Equal(TransportOrderStatus.Cancelled, order.Status);
        Assert.Equal(expected, order.CancellationReason);
    }

    [Theory]
    [Trait("Rule", "BR-006")]
    [InlineData(TransportOrderStatus.Draft)]
    [InlineData(TransportOrderStatus.Approved)]
    [InlineData(TransportOrderStatus.Assigned)]
    [InlineData(TransportOrderStatus.InTransit)]
    [InlineData(TransportOrderStatus.Settled)]
    [InlineData(TransportOrderStatus.Cancelled)]
    public void EnsureCanBeSettled_NotDelivered_ThrowsBR006(TransportOrderStatus status)
    {
        var order = TestData.Order(status);

        var ex = Assert.Throws<InvalidStatusTransitionException>(order.EnsureCanBeSettled);

        Assert.Equal(BusinessRuleIds.SettleOnlyDelivered, ex.RuleId);
    }

    [Theory]
    [Trait("Rule", "BR-010")]
    [InlineData(VehicleStatus.Available, true)]
    [InlineData(VehicleStatus.Reserved, true)]
    [InlineData(VehicleStatus.InTransit, true)]
    [InlineData(VehicleStatus.Maintenance, false)]
    [InlineData(VehicleStatus.OutOfService, false)]
    public void Vehicle_IsInService_FalseForMaintenanceAndOutOfService_BR010(VehicleStatus status, bool expected)
    {
        Assert.Equal(expected, TestData.Vehicle(status).IsInService);
    }

    [Fact]
    [Trait("Rule", "BR-003")]
    public void Vehicle_Touch_IncrementsConcurrencyVersion_BR003()
    {
        var vehicle = TestData.Vehicle();

        vehicle.Touch(Now);

        Assert.Equal(2, vehicle.Version);
        Assert.Equal(Now, vehicle.UpdatedAt);
    }
}

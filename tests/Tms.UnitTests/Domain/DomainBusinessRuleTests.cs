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
    [Trait("Rule", "ASSIGN_ONLY_APPROVED")]
    [InlineData(TransportOrderStatus.Draft)]
    [InlineData(TransportOrderStatus.Assigned)]
    [InlineData(TransportOrderStatus.InTransit)]
    [InlineData(TransportOrderStatus.Cancelled)]
    public void AssignVehicle_OrderNotApproved_Throws(TransportOrderStatus status)
    {
        var order = TestData.Order(status);

        var ex = Assert.Throws<InvalidStatusTransitionException>(() => order.AssignVehicle(TestData.Vehicle(), Now));

        Assert.Equal(BusinessRuleIds.AssignOnlyApproved, ex.RuleId);
        Assert.Null(order.AssignedVehicleId);
    }

    [Fact]
    [Trait("Rule", "ASSIGN_ONLY_APPROVED")]
    public void AssignVehicle_ApprovedOrder_SetsVehicleAndAssigned()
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
    [Trait("Rule", "START_ONLY_ASSIGNED")]
    public void StartShipment_AssignedWithoutVehicle_Throws()
    {
        var order = TestData.Order(TransportOrderStatus.Assigned);
        order.AssignedVehicleId = null;

        var ex = Assert.Throws<InvalidStatusTransitionException>(() => order.StartShipment(Now));

        Assert.Equal(BusinessRuleIds.StartOnlyAssigned, ex.RuleId);
        Assert.Equal(TransportOrderStatus.Assigned, order.Status);
    }

    [Theory]
    [Trait("Rule", "START_ONLY_ASSIGNED")]
    [InlineData(TransportOrderStatus.Draft)]
    [InlineData(TransportOrderStatus.Approved)]
    [InlineData(TransportOrderStatus.InTransit)]
    [InlineData(TransportOrderStatus.Delivered)]
    public void StartShipment_WrongStatus_Throws(TransportOrderStatus status)
    {
        var order = TestData.Order(status);
        order.AssignedVehicleId = 3;

        var ex = Assert.Throws<InvalidStatusTransitionException>(() => order.StartShipment(Now));

        Assert.Equal(BusinessRuleIds.StartOnlyAssigned, ex.RuleId);
    }

    [Theory]
    [Trait("Rule", "CANCELLATION_RESTRICTED")]
    [InlineData(TransportOrderStatus.InTransit)]
    [InlineData(TransportOrderStatus.Delivered)]
    [InlineData(TransportOrderStatus.Settled)]
    [InlineData(TransportOrderStatus.Cancelled)]
    public void Cancel_StartedOrFinishedOrder_Throws(TransportOrderStatus status)
    {
        var order = TestData.Order(status);

        var ex = Assert.Throws<InvalidStatusTransitionException>(() => order.Cancel("too late", Now));

        Assert.Equal(BusinessRuleIds.CancellationRestricted, ex.RuleId);
        Assert.Equal(status, order.Status);
        Assert.False(order.CanBeCancelled);
    }

    [Theory]
    [Trait("Rule", "CANCELLATION_RESTRICTED")]
    [InlineData("  Customer withdrew  ", "Customer withdrew")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Cancel_DraftOrder_SetsCancelledAndNormalizedReason(string? reason, string? expected)
    {
        var order = TestData.Order(TransportOrderStatus.Draft);

        order.Cancel(reason, Now);

        Assert.Equal(TransportOrderStatus.Cancelled, order.Status);
        Assert.Equal(expected, order.CancellationReason);
    }

    [Theory]
    [Trait("Rule", "SETTLE_ONLY_DELIVERED")]
    [InlineData(TransportOrderStatus.Draft)]
    [InlineData(TransportOrderStatus.Approved)]
    [InlineData(TransportOrderStatus.Assigned)]
    [InlineData(TransportOrderStatus.InTransit)]
    [InlineData(TransportOrderStatus.Settled)]
    [InlineData(TransportOrderStatus.Cancelled)]
    public void EnsureCanBeSettled_NotDelivered_Throws(TransportOrderStatus status)
    {
        var order = TestData.Order(status);

        var ex = Assert.Throws<InvalidStatusTransitionException>(order.EnsureCanBeSettled);

        Assert.Equal(BusinessRuleIds.SettleOnlyDelivered, ex.RuleId);
    }

    [Theory]
    [Trait("Rule", "VEHICLE_NOT_IN_SERVICE")]
    [InlineData(VehicleStatus.Available, true)]
    [InlineData(VehicleStatus.Reserved, true)]
    [InlineData(VehicleStatus.InTransit, true)]
    [InlineData(VehicleStatus.Maintenance, false)]
    [InlineData(VehicleStatus.OutOfService, false)]
    public void Vehicle_IsInService_FalseForMaintenanceAndOutOfService(VehicleStatus status, bool expected)
    {
        Assert.Equal(expected, TestData.Vehicle(status).IsInService);
    }

    [Fact]
    [Trait("Rule", "NO_OVERLAPPING_RESERVATIONS")]
    public void Vehicle_Touch_IncrementsConcurrencyVersion()
    {
        var vehicle = TestData.Vehicle();

        vehicle.Touch(Now);

        Assert.Equal(2, vehicle.Version);
        Assert.Equal(Now, vehicle.UpdatedAt);
    }
}

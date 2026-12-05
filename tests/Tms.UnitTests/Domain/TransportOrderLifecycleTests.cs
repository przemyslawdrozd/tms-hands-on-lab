using Tms.Core;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.Core.Models;
using Tms.UnitTests.TestSupport;

namespace Tms.UnitTests.Domain;

/// <summary>Full lifecycle transition table of <see cref="TransportOrder"/> (plan section 5).</summary>
public class TransportOrderLifecycleTests
{
    public enum Operation
    {
        Approve,
        AssignVehicle,
        StartShipment,
        MarkDelivered,
        MarkSettled,
        Cancel,
    }

    private static readonly DateTime Now = TestData.Now.AddHours(1);

    private static readonly Dictionary<(TransportOrderStatus From, Operation Op), TransportOrderStatus> Allowed = new()
    {
        [(TransportOrderStatus.Draft, Operation.Approve)] = TransportOrderStatus.Approved,
        [(TransportOrderStatus.Approved, Operation.AssignVehicle)] = TransportOrderStatus.Assigned,
        [(TransportOrderStatus.Assigned, Operation.StartShipment)] = TransportOrderStatus.InTransit,
        [(TransportOrderStatus.InTransit, Operation.MarkDelivered)] = TransportOrderStatus.Delivered,
        [(TransportOrderStatus.Delivered, Operation.MarkSettled)] = TransportOrderStatus.Settled,
        [(TransportOrderStatus.Draft, Operation.Cancel)] = TransportOrderStatus.Cancelled,
        [(TransportOrderStatus.Approved, Operation.Cancel)] = TransportOrderStatus.Cancelled,
        [(TransportOrderStatus.Assigned, Operation.Cancel)] = TransportOrderStatus.Cancelled,
    };

    public static TheoryData<TransportOrderStatus, Operation, TransportOrderStatus> AllowedTransitions()
    {
        var data = new TheoryData<TransportOrderStatus, Operation, TransportOrderStatus>();
        foreach (var ((from, op), to) in Allowed)
        {
            data.Add(from, op, to);
        }

        return data;
    }

    public static TheoryData<TransportOrderStatus, Operation, string> ForbiddenTransitions()
    {
        var data = new TheoryData<TransportOrderStatus, Operation, string>();
        foreach (var from in Enum.GetValues<TransportOrderStatus>())
        {
            foreach (var op in Enum.GetValues<Operation>())
            {
                if (!Allowed.ContainsKey((from, op)))
                {
                    data.Add(from, op, ExpectedRuleId(op));
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllowedTransitions))]
    public void Transition_Allowed_ChangesStatusAndUpdatedAt(
        TransportOrderStatus from, Operation operation, TransportOrderStatus expected)
    {
        var order = OrderIn(from);

        Apply(order, operation);

        Assert.Equal(expected, order.Status);
        Assert.Equal(Now, order.UpdatedAt);
    }

    [Theory]
    [MemberData(nameof(ForbiddenTransitions))]
    public void Transition_Forbidden_ThrowsInvalidStatusTransitionAndKeepsStatus(
        TransportOrderStatus from, Operation operation, string expectedRuleId)
    {
        var order = OrderIn(from);

        var ex = Assert.Throws<InvalidStatusTransitionException>(() => Apply(order, operation));

        Assert.Equal(expectedRuleId, ex.RuleId);
        Assert.Equal(from, order.Status);
        Assert.Equal(TestData.Now, order.UpdatedAt);
    }

    [Fact]
    public void TransitionTable_CoversEveryStatusAndOperation()
    {
        var total = Enum.GetValues<TransportOrderStatus>().Length * Enum.GetValues<Operation>().Length;
        Assert.Equal(total, AllowedTransitions().Count + ForbiddenTransitions().Count);
    }

    [Fact]
    public void UpdateDetails_OnlyInDraft()
    {
        var draft = OrderIn(TransportOrderStatus.Draft);
        draft.UpdateDetails("C", "O", "D", "Cargo", 1m, 2m, TestData.Pickup, TestData.Delivery, Now);
        Assert.Equal("C", draft.CustomerName);

        var approved = OrderIn(TransportOrderStatus.Approved);
        var ex = Assert.Throws<InvalidStatusTransitionException>(() =>
            approved.UpdateDetails("C", "O", "D", "Cargo", 1m, 2m, TestData.Pickup, TestData.Delivery, Now));
        Assert.Equal(BusinessRuleIds.Lifecycle, ex.RuleId);
    }

    private static string ExpectedRuleId(Operation operation) => operation switch
    {
        Operation.AssignVehicle => BusinessRuleIds.AssignOnlyApproved,
        Operation.StartShipment => BusinessRuleIds.StartOnlyAssigned,
        Operation.MarkSettled => BusinessRuleIds.SettleOnlyDelivered,
        Operation.Cancel => BusinessRuleIds.CancellationRestricted,
        _ => BusinessRuleIds.Lifecycle,
    };

    private static TransportOrder OrderIn(TransportOrderStatus status)
    {
        var order = TestData.Order(status);
        if (status is not (TransportOrderStatus.Draft or TransportOrderStatus.Approved))
        {
            var vehicle = TestData.Vehicle();
            vehicle.Id = 7;
            order.AssignedVehicle = vehicle;
            order.AssignedVehicleId = vehicle.Id;
        }

        return order;
    }

    private static void Apply(TransportOrder order, Operation operation)
    {
        switch (operation)
        {
            case Operation.Approve: order.Approve(Now); break;
            case Operation.AssignVehicle: order.AssignVehicle(new Vehicle { Id = 42 }, Now); break;
            case Operation.StartShipment: order.StartShipment(Now); break;
            case Operation.MarkDelivered: order.MarkDelivered(Now); break;
            case Operation.MarkSettled: order.MarkSettled(Now); break;
            case Operation.Cancel: order.Cancel("reason", Now); break;
            default: throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }
}

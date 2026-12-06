using Tms.Core.Enums;
using Tms.Core.Exceptions;

namespace Tms.Core.Models;

/// <summary>
/// Transport order aggregate root. Status changes only through the lifecycle methods below;
/// any transition not listed in the lifecycle table throws <see cref="InvalidStatusTransitionException"/>.
/// </summary>
public class TransportOrder
{
    public int Id { get; set; }

    public string OrderNumber { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public string Origin { get; set; } = string.Empty;

    public string Destination { get; set; } = string.Empty;

    public string CargoDescription { get; set; } = string.Empty;

    public decimal CargoWeightKg { get; set; }

    public decimal DistanceKm { get; set; }

    public DateTime PlannedPickupDate { get; set; }

    public DateTime PlannedDeliveryDate { get; set; }

    public int? AssignedVehicleId { get; set; }

    public Vehicle? AssignedVehicle { get; set; }

    public TransportOrderStatus Status { get; set; } = TransportOrderStatus.Draft;

    public string? CancellationReason { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Shipment? Shipment { get; set; }

    public Settlement? Settlement { get; set; }

    public ICollection<VehicleReservation> Reservations { get; set; } = new List<VehicleReservation>();

    public ICollection<DelayAlert> DelayAlerts { get; set; } = new List<DelayAlert>();

    public bool CanBeCancelled =>
        Status is TransportOrderStatus.Draft or TransportOrderStatus.Approved or TransportOrderStatus.Assigned;

    public void UpdateDetails(
        string customerName,
        string origin,
        string destination,
        string cargoDescription,
        decimal cargoWeightKg,
        decimal distanceKm,
        DateTime plannedPickupDate,
        DateTime plannedDeliveryDate,
        DateTime now)
    {
        if (Status != TransportOrderStatus.Draft)
        {
            throw new InvalidStatusTransitionException(
                $"Transport order {OrderNumber} can be edited only in status Draft (current status: {Status}).");
        }

        CustomerName = customerName;
        Origin = origin;
        Destination = destination;
        CargoDescription = cargoDescription;
        CargoWeightKg = cargoWeightKg;
        DistanceKm = distanceKm;
        PlannedPickupDate = plannedPickupDate;
        PlannedDeliveryDate = plannedDeliveryDate;
        UpdatedAt = now;
    }

    public void Approve(DateTime now)
    {
        EnsureStatus(TransportOrderStatus.Draft, "approved");
        Status = TransportOrderStatus.Approved;
        UpdatedAt = now;
    }

    /// <summary>BR-001: a vehicle can be assigned only to an Approved order.</summary>
    public void EnsureCanAssignVehicle()
    {
        if (Status != TransportOrderStatus.Approved)
        {
            throw new InvalidStatusTransitionException(
                $"A vehicle can be assigned only to an Approved transport order; {OrderNumber} is {Status}.",
                BusinessRuleIds.AssignOnlyApproved);
        }
    }

    public void AssignVehicle(Vehicle vehicle, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        EnsureCanAssignVehicle();
        AssignedVehicle = vehicle;
        AssignedVehicleId = vehicle.Id;
        Status = TransportOrderStatus.Assigned;
        UpdatedAt = now;
    }

    /// <summary>BR-004: a shipment can start only when the order is Assigned and has an assigned vehicle.</summary>
    public void EnsureCanStartShipment()
    {
        if (Status != TransportOrderStatus.Assigned || AssignedVehicleId is null)
        {
            throw new InvalidStatusTransitionException(
                $"A shipment can start only for an Assigned transport order with an assigned vehicle; {OrderNumber} is {Status}.",
                BusinessRuleIds.StartOnlyAssigned);
        }
    }

    public void StartShipment(DateTime now)
    {
        EnsureCanStartShipment();
        Status = TransportOrderStatus.InTransit;
        UpdatedAt = now;
    }

    public void MarkDelivered(DateTime now)
    {
        EnsureStatus(TransportOrderStatus.InTransit, "marked as delivered");
        Status = TransportOrderStatus.Delivered;
        UpdatedAt = now;
    }

    /// <summary>BR-006: settlement only for Delivered orders.</summary>
    public void EnsureCanBeSettled()
    {
        if (Status != TransportOrderStatus.Delivered)
        {
            throw new InvalidStatusTransitionException(
                $"A settlement can be created only for a Delivered transport order; {OrderNumber} is {Status}.",
                BusinessRuleIds.SettleOnlyDelivered);
        }
    }

    public void MarkSettled(DateTime now)
    {
        EnsureCanBeSettled();
        Status = TransportOrderStatus.Settled;
        UpdatedAt = now;
    }

    /// <summary>BR-005: only Draft, Approved and Assigned orders can be cancelled.</summary>
    public void Cancel(string? reason, DateTime now)
    {
        if (!CanBeCancelled)
        {
            throw new InvalidStatusTransitionException(
                $"Transport order {OrderNumber} cannot be cancelled in status {Status}.",
                BusinessRuleIds.CancellationRestricted);
        }

        Status = TransportOrderStatus.Cancelled;
        CancellationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        UpdatedAt = now;
    }

    private void EnsureStatus(TransportOrderStatus expected, string operation)
    {
        if (Status != expected)
        {
            throw new InvalidStatusTransitionException(
                $"Transport order {OrderNumber} cannot be {operation} in status {Status} (expected {expected}).");
        }
    }
}

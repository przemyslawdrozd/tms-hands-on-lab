using Tms.Core.Enums;

namespace Tms.Core.Models;

/// <summary>Reservation of a vehicle for the half-open interval [StartsAt, EndsAt).</summary>
public class VehicleReservation
{
    public int Id { get; set; }

    public int VehicleId { get; set; }

    public Vehicle? Vehicle { get; set; }

    public int TransportOrderId { get; set; }

    public TransportOrder? TransportOrder { get; set; }

    public DateTime StartsAt { get; set; }

    public DateTime EndsAt { get; set; }

    public ReservationStatus Status { get; set; } = ReservationStatus.Active;

    public DateTime CreatedAt { get; set; }

    public DateTime? ReleasedAt { get; set; }

    /// <summary>Half-open interval overlap: touching boundaries do not collide.</summary>
    public static bool Overlaps(DateTime startA, DateTime endA, DateTime startB, DateTime endB) =>
        startA < endB && startB < endA;
}

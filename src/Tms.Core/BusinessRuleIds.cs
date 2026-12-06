namespace Tms.Core;

/// <summary>Business rule identifiers returned as <c>ruleId</c> in Problem Details responses.</summary>
public static class BusinessRuleIds
{
    public const string AssignOnlyApproved = "ASSIGN_ONLY_APPROVED";
    public const string VehicleCapacity = "VEHICLE_CAPACITY";
    public const string NoOverlappingReservations = "NO_OVERLAPPING_RESERVATIONS";
    public const string StartOnlyAssigned = "START_ONLY_ASSIGNED";
    public const string CancellationRestricted = "CANCELLATION_RESTRICTED";
    public const string SettleOnlyDelivered = "SETTLE_ONLY_DELIVERED";
    public const string SingleSettlement = "SINGLE_SETTLEMENT";
    public const string DeliveryAfterPickup = "DELIVERY_AFTER_PICKUP";
    public const string PositiveValues = "POSITIVE_VALUES";
    public const string VehicleNotInService = "VEHICLE_NOT_IN_SERVICE";
    public const string Lifecycle = "LIFECYCLE";
}

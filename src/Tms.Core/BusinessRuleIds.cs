namespace Tms.Core;

/// <summary>Business rule identifiers returned as <c>ruleId</c> in Problem Details responses.</summary>
public static class BusinessRuleIds
{
    public const string AssignOnlyApproved = "BR-001";
    public const string VehicleCapacity = "BR-002";
    public const string NoOverlappingReservations = "BR-003";
    public const string StartOnlyAssigned = "BR-004";
    public const string CancellationRestricted = "BR-005";
    public const string SettleOnlyDelivered = "BR-006";
    public const string SingleSettlement = "BR-007";
    public const string DeliveryAfterPickup = "BR-008";
    public const string PositiveValues = "BR-009";
    public const string VehicleNotInService = "BR-010";
    public const string DelayAlerts = "BR-011";
    public const string Lifecycle = "LIFECYCLE";
}

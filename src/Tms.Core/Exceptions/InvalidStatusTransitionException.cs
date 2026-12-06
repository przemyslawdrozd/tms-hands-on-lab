namespace Tms.Core.Exceptions;

/// <summary>
/// Invalid transport order status transition (HTTP 409). Rule id defaults to <c>LIFECYCLE</c>;
/// transitions guarded by a specific business rule (see <see cref="BusinessRuleIds"/>) carry that rule id.
/// </summary>
public class InvalidStatusTransitionException : BusinessRuleViolationException
{
    public const string LifecycleRuleId = "LIFECYCLE";

    public InvalidStatusTransitionException(string message, string ruleId = LifecycleRuleId)
        : base(ruleId, message)
    {
    }
}

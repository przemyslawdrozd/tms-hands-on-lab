namespace Tms.Core.Exceptions;

/// <summary>A business rule (BR-00x) or lifecycle rule was violated (HTTP 409).</summary>
public class BusinessRuleViolationException : Exception
{
    public BusinessRuleViolationException(string ruleId, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        RuleId = ruleId;
    }

    public string RuleId { get; }
}

namespace Tms.Core.Exceptions;

/// <summary>Input validation failed (HTTP 400). <see cref="RuleId"/> is set for date-order and positive-value violations.</summary>
public class RequestValidationException : Exception
{
    public RequestValidationException(string? ruleId, IDictionary<string, string[]> errors)
        : base(BuildMessage(errors))
    {
        RuleId = ruleId;
        Errors = new Dictionary<string, string[]>(errors);
    }

    public RequestValidationException(string? ruleId, string field, string error)
        : this(ruleId, new Dictionary<string, string[]> { [field] = [error] })
    {
    }

    public string? RuleId { get; }

    public IReadOnlyDictionary<string, string[]> Errors { get; }

    private static string BuildMessage(IDictionary<string, string[]> errors) =>
        "One or more validation errors occurred: " +
        string.Join("; ", errors.SelectMany(e => e.Value.Select(v => $"{e.Key}: {v}")));
}

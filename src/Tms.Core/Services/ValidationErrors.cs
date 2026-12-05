using Tms.Core.Exceptions;

namespace Tms.Core.Services;

/// <summary>Collects field validation errors and throws a single <see cref="RequestValidationException"/>.</summary>
public sealed class ValidationErrors
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);
    private string? _ruleId;

    public bool HasErrors => _errors.Count > 0;

    public ValidationErrors Add(string field, string message, string? ruleId = null)
    {
        if (!_errors.TryGetValue(field, out var list))
        {
            list = [];
            _errors[field] = list;
        }

        list.Add(message);
        _ruleId ??= ruleId;
        return this;
    }

    public ValidationErrors Required(string field, string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Add(field, $"The {field} field is required.");
        }
        else if (value.Trim().Length > maxLength)
        {
            Add(field, $"The {field} field must not exceed {maxLength} characters.");
        }

        return this;
    }

    public ValidationErrors MaxLength(string field, string? value, int maxLength)
    {
        if (value is not null && value.Trim().Length > maxLength)
        {
            Add(field, $"The {field} field must not exceed {maxLength} characters.");
        }

        return this;
    }

    /// <summary>BR-009: numeric values must be greater than zero.</summary>
    public ValidationErrors Positive(string field, decimal value)
    {
        if (value <= 0)
        {
            Add(field, $"The {field} field must be greater than 0.", BusinessRuleIds.PositiveValues);
        }

        return this;
    }

    public void ThrowIfAny()
    {
        if (HasErrors)
        {
            throw new RequestValidationException(
                _ruleId,
                _errors.ToDictionary(e => e.Key, e => e.Value.ToArray(), StringComparer.Ordinal));
        }
    }
}

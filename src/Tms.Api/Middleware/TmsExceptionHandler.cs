using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Tms.Core;
using Tms.Core.Exceptions;
using Tms.Core.Services;

namespace Tms.Api.Middleware;

/// <summary>
/// Central exception → RFC 9457 Problem Details mapping:
/// 400 validation (with errors and optional ruleId), 404 not found, 409 business rule / lifecycle / concurrency /
/// unique violation (ruleId), 500 unhandled (generic detail, full exception only in logs).
/// </summary>
public sealed class TmsExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<TmsExceptionHandler> logger)
    : IExceptionHandler
{
    public const string RuleIdExtension = "ruleId";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problem = Map(httpContext, exception);
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private ProblemDetails Map(HttpContext httpContext, Exception exception)
    {
        var path = httpContext.Request.Path.Value;
        var method = httpContext.Request.Method;

        switch (exception)
        {
            case RequestValidationException validation:
                logger.LogWarning(
                    "Validation failed for {Method} {Path} (rule {RuleId}): {Errors}",
                    method, path, validation.RuleId ?? "-", validation.Message);
                var validationProblem = new ValidationProblemDetails(validation.Errors.ToDictionary(e => e.Key, e => e.Value))
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "One or more validation errors occurred.",
                    Detail = validation.RuleId is null
                        ? "The request contains invalid data."
                        : $"The request violates business rule {validation.RuleId}.",
                };
                if (validation.RuleId is not null)
                {
                    validationProblem.Extensions[RuleIdExtension] = validation.RuleId;
                }

                return validationProblem;

            case NotFoundException notFound:
                logger.LogInformation("Not found for {Method} {Path}: {Message}", method, path, notFound.Message);
                return new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "Resource not found.",
                    Detail = notFound.Message,
                };

            case BusinessRuleViolationException rule:
                logger.LogWarning(
                    "Business rule {RuleId} violated for {Method} {Path}: {Message}",
                    rule.RuleId, method, path, rule.Message);
                return Conflict(rule.RuleId, rule.RuleId == BusinessRuleIds.Lifecycle
                    ? "Invalid status transition."
                    : "Business rule violation.", rule.Message);

            case DbUpdateConcurrencyException:
                logger.LogWarning(exception, "Concurrency conflict for {Method} {Path}", method, path);
                return Conflict(
                    BusinessRuleIds.NoOverlappingReservations,
                    "Concurrency conflict.",
                    "The data was modified concurrently by another operation. Reload and try again.");

            case DbUpdateException dbUpdate when PersistenceGuard.Translate(dbUpdate) is { } translated:
                logger.LogWarning(
                    "Database rule {RuleId} violated for {Method} {Path}: {Message}",
                    translated.RuleId, method, path, translated.Message);
                return Conflict(translated.RuleId, "Business rule violation.", translated.Message);

            case BadHttpRequestException badRequest:
                logger.LogWarning("Bad request for {Method} {Path}: {Message}", method, path, badRequest.Message);
                return new ProblemDetails
                {
                    Status = badRequest.StatusCode,
                    Title = "Bad request.",
                    Detail = badRequest.Message,
                };

            default:
                logger.LogError(exception, "Unhandled exception for {Method} {Path}", method, path);
                return new ProblemDetails
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "An unexpected error occurred.",
                    Detail = "An unexpected error occurred. Use the traceId when contacting support.",
                };
        }
    }

    private static ProblemDetails Conflict(string ruleId, string title, string detail)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = title,
            Detail = detail,
        };
        problem.Extensions[RuleIdExtension] = ruleId;
        return problem;
    }
}

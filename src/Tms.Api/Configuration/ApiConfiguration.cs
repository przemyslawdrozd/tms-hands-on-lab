using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Tms.Api.Middleware;

namespace Tms.Api.Configuration;

public static class ApiConfiguration
{
    public const string DevelopmentCorsPolicy = "AngularDevServer";
    public const string AngularDevServerOrigin = "http://localhost:4200";

    public static IServiceCollection AddTmsApi(this IServiceCollection services)
    {
        services.AddControllers()
            .AddJsonOptions(o => ConfigureJson(o.JsonSerializerOptions));

        // Used by ProblemDetails writing and the OpenAPI document generator.
        services.ConfigureHttpJsonOptions(o => ConfigureJson(o.SerializerOptions));

        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
            {
                context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
                context.ProblemDetails.Extensions.TryAdd(
                    "traceId",
                    System.Diagnostics.Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
            };
        });
        services.AddExceptionHandler<TmsExceptionHandler>();

        services.AddCors(options => options.AddPolicy(DevelopmentCorsPolicy, policy =>
            policy.WithOrigins(AngularDevServerOrigin).AllowAnyHeader().AllowAnyMethod()));

        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "TMS AI Engineering Lab API";
            document.Info.Version = "v1";
            document.Info.Description =
                "Phase 1 shared core: transport orders, fleet, tracking, settlements and dashboard. " +
                "Errors use RFC 9457 Problem Details with an optional ruleId (BR-001..BR-010, LIFECYCLE). " +
                "BR-011 delay-event replays return the existing event successfully.";
            return Task.CompletedTask;
        }));

        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["db"]);

        return services;
    }

    public static void MapTmsHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResultStatusCodes =
            {
                [HealthStatus.Healthy] = StatusCodes.Status200OK,
                [HealthStatus.Degraded] = StatusCodes.Status200OK,
                [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
            },
            ResponseWriter = WriteHealthResponseAsync,
        });
    }

    private static void ConfigureJson(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.Converters.Add(new JsonStringEnumConverter());
    }

    private static Task WriteHealthResponseAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        var payload = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
            }),
        };
        return context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonSerializerOptions.Web));
    }
}

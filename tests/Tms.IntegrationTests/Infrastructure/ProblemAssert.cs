using System.Net;
using System.Text.Json;

namespace Tms.IntegrationTests.Infrastructure;

/// <summary>Assertions for RFC 9457 Problem Details responses produced by the API.</summary>
public static class ProblemAssert
{
    public const string ProblemJson = "application/problem+json";

    /// <param name="ruleId">Expected <c>ruleId</c>; <c>null</c> asserts that no ruleId is present.</param>
    public static async Task<JsonElement> HasProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string? ruleId)
    {
        await TmsApiClient.AssertStatusAsync(response, expectedStatus);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(body);
        var problem = document.RootElement.Clone();

        Assert.Equal((int)expectedStatus, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("title").GetString()), body);
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()), body);
        Assert.Equal(response.RequestMessage!.RequestUri!.AbsolutePath, problem.GetProperty("instance").GetString());

        if (ruleId is null)
        {
            Assert.False(problem.TryGetProperty("ruleId", out _), body);
        }
        else
        {
            Assert.Equal(ruleId, problem.GetProperty("ruleId").GetString());
        }

        return problem;
    }

    /// <summary>400 ValidationProblemDetails whose <c>errors</c> contain all <paramref name="fields"/>.</summary>
    public static async Task<JsonElement> HasValidationProblemAsync(
        HttpResponseMessage response,
        string? ruleId,
        params string[] fields)
    {
        var problem = await HasProblemAsync(response, HttpStatusCode.BadRequest, ruleId);
        var errors = problem.GetProperty("errors");
        foreach (var field in fields)
        {
            Assert.True(errors.TryGetProperty(field, out var messages), $"Missing validation error for '{field}': {errors}");
            Assert.True(messages.GetArrayLength() > 0);
        }

        return problem;
    }
}

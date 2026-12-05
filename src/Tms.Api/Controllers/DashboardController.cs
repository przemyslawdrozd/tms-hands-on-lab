using Microsoft.AspNetCore.Mvc;
using Tms.Core.DTOs;
using Tms.Core.Services;

namespace Tms.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public class DashboardController(DashboardService dashboard) : ControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType<DashboardSummaryDto>(StatusCodes.Status200OK)]
    public Task<DashboardSummaryDto> GetSummary(CancellationToken ct) => dashboard.GetSummaryAsync(ct);
}

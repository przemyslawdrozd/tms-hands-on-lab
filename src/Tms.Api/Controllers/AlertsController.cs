using Microsoft.AspNetCore.Mvc;
using Tms.Core.DTOs;
using Tms.Core.Exceptions;
using Tms.Core.Services;

namespace Tms.Api.Controllers;

[ApiController]
[Route("api/alerts")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public class AlertsController(DelayAlertService alerts) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DelayAlertDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<DelayAlertDto>>> GetActive(
        [FromQuery] string status = "active", CancellationToken ct = default)
    {
        if (!string.Equals(status, "active", StringComparison.OrdinalIgnoreCase))
        {
            throw new RequestValidationException(null, "status", "Only the active alert filter is supported.");
        }

        return Ok(await alerts.GetActiveAsync(ct));
    }
}

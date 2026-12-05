using Microsoft.AspNetCore.Mvc;
using Tms.Core.DTOs;
using Tms.Core.Services;

namespace Tms.Api.Controllers;

[ApiController]
[Route("api/settlements")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public class SettlementsController(SettlementService settlements) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SettlementDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<SettlementDto>> GetAll(CancellationToken ct) => settlements.GetAllAsync(ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<SettlementDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<SettlementDto> GetById(int id, CancellationToken ct) => settlements.GetByIdAsync(id, ct);
}

using Microsoft.AspNetCore.Mvc;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.Core.Services;

namespace Tms.Api.Controllers;

[ApiController]
[Route("api/vehicles")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public class VehiclesController(VehicleService vehicles, VehicleAssignmentService assignments) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<VehicleDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<VehicleDto>> GetAll([FromQuery] VehicleStatus? status, CancellationToken ct) =>
        vehicles.GetAllAsync(status, ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<VehicleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<VehicleDto> GetById(int id, CancellationToken ct) => vehicles.GetByIdAsync(id, ct);

    /// <summary>
    /// Vehicles available for a transport order (<c>transportOrderId</c>) or for a period
    /// (<c>from</c>, <c>to</c>, optional <c>minCapacityKg</c>).
    /// </summary>
    [HttpGet("available")]
    [ProducesResponseType<IReadOnlyList<VehicleDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IReadOnlyList<VehicleDto>> GetAvailable(
        [FromQuery] int? transportOrderId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] decimal? minCapacityKg,
        CancellationToken ct)
    {
        if (transportOrderId is { } orderId)
        {
            return assignments.GetAvailableVehiclesForOrderAsync(orderId, ct);
        }

        if (from is null && to is null)
        {
            throw new RequestValidationException(
                null,
                "transportOrderId",
                "Specify either transportOrderId or the from/to period.");
        }

        return assignments.GetAvailableVehiclesAsync(from, to, minCapacityKg, ct);
    }

    [HttpGet("{id:int}/reservations")]
    [ProducesResponseType<IReadOnlyList<VehicleReservationDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IReadOnlyList<VehicleReservationDto>> GetReservations(int id, CancellationToken ct) =>
        vehicles.GetReservationsAsync(id, ct);

    [HttpPost]
    [ProducesResponseType<VehicleDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<VehicleDto>> Create(CreateVehicleRequest request, CancellationToken ct)
    {
        var vehicle = await vehicles.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = vehicle.Id }, vehicle);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<VehicleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public Task<VehicleDto> Update(int id, UpdateVehicleRequest request, CancellationToken ct) =>
        vehicles.UpdateAsync(id, request, ct);
}

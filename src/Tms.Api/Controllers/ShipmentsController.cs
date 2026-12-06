using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Services;

namespace Tms.Api.Controllers;

[ApiController]
[Route("api/shipments")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public class ShipmentsController(ShipmentService shipments) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ShipmentDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<ShipmentDto>> GetAll([FromQuery] ShipmentStatus? status, CancellationToken ct) =>
        shipments.GetAllAsync(status, ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ShipmentDto> GetById(int id, CancellationToken ct) => shipments.GetByIdAsync(id, ct);

    /// <summary>Tracking events in chronological order.</summary>
    [HttpGet("{id:int}/events")]
    [ProducesResponseType<IReadOnlyList<TrackingEventDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IReadOnlyList<TrackingEventDto>> GetEvents(int id, CancellationToken ct) =>
        shipments.GetEventsAsync(id, ct);

    /// <summary>Adds a manual tracking event (VehicleDeparted, LocationUpdated, ShipmentDelayed).</summary>
    [HttpPost("{id:int}/events")]
    [ProducesResponseType<TrackingEventDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<TrackingEventDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<TrackingEventDto>> AddEvent(int id, AddTrackingEventRequest request, CancellationToken ct)
    {
        var result = await shipments.RegisterEventAsync(id, request, ct);
        return result.Created
            ? CreatedAtAction(nameof(GetEvents), new { id }, result.Event)
            : Ok(result.Event);
    }

    /// <summary>Marks the shipment as delivered (order → Delivered, reservation → Completed).</summary>
    [HttpPost("{id:int}/deliver")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public Task<ShipmentDto> Deliver(
        int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] DeliverShipmentRequest? request,
        CancellationToken ct) =>
        shipments.DeliverAsync(id, request, ct);
}

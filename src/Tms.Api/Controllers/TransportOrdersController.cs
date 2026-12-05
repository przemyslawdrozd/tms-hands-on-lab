using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Services;

namespace Tms.Api.Controllers;

[ApiController]
[Route("api/transport-orders")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public class TransportOrdersController(
    TransportOrderService orders,
    VehicleAssignmentService assignments,
    ShipmentService shipments,
    SettlementService settlements) : ControllerBase
{
    /// <summary>Lists transport orders (newest first), optionally filtered by status.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TransportOrderDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<TransportOrderDto>> GetAll([FromQuery] TransportOrderStatus? status, CancellationToken ct) =>
        orders.GetAllAsync(status, ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<TransportOrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<TransportOrderDto> GetById(int id, CancellationToken ct) => orders.GetByIdAsync(id, ct);

    /// <summary>Creates a Draft transport order.</summary>
    [HttpPost]
    [ProducesResponseType<TransportOrderDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<TransportOrderDto>> Create(SaveTransportOrderRequest request, CancellationToken ct)
    {
        var order = await orders.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    /// <summary>Updates a transport order (Draft only).</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<TransportOrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public Task<TransportOrderDto> Update(int id, SaveTransportOrderRequest request, CancellationToken ct) =>
        orders.UpdateAsync(id, request, ct);

    [HttpPost("{id:int}/approve")]
    [ProducesResponseType<TransportOrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public Task<TransportOrderDto> Approve(int id, CancellationToken ct) => orders.ApproveAsync(id, ct);

    /// <summary>Assigns a vehicle (BR-001, BR-002, BR-003, BR-010).</summary>
    [HttpPost("{id:int}/assign-vehicle")]
    [ProducesResponseType<TransportOrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public Task<TransportOrderDto> AssignVehicle(int id, AssignVehicleRequest request, CancellationToken ct) =>
        assignments.AssignVehicleAsync(id, request, ct);

    /// <summary>Cancels a Draft/Approved/Assigned order and releases its reservation (BR-005).</summary>
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType<TransportOrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public Task<TransportOrderDto> Cancel(
        int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelTransportOrderRequest? request,
        CancellationToken ct) =>
        orders.CancelAsync(id, request, ct);

    /// <summary>Starts the shipment of an Assigned order (BR-004, BR-010).</summary>
    [HttpPost("{id:int}/start-shipment")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<ShipmentDto>> StartShipment(int id, CancellationToken ct)
    {
        var shipment = await shipments.StartShipmentAsync(id, ct);
        return CreatedAtAction(nameof(ShipmentsController.GetById), "Shipments", new { id = shipment.Id }, shipment);
    }

    /// <summary>Creates the settlement of a Delivered order (BR-006, BR-007, BR-009).</summary>
    [HttpPost("{id:int}/settlement")]
    [ProducesResponseType<SettlementDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<SettlementDto>> CreateSettlement(
        int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateSettlementRequest? request,
        CancellationToken ct)
    {
        var settlement = await settlements.CreateAsync(id, request ?? new CreateSettlementRequest(), ct);
        return CreatedAtAction(nameof(SettlementsController.GetById), "Settlements", new { id = settlement.Id }, settlement);
    }
}

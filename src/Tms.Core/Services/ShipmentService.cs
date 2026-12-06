using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.Core.Interfaces;
using Tms.Core.Models;

namespace Tms.Core.Services;

/// <summary>Shipment execution: start (BR-004, BR-010), tracking events and delivery.</summary>
public class ShipmentService(ITmsDbContext db, TimeProvider timeProvider, ILogger<ShipmentService> logger)
{
    public const int MaxLocationLength = 200;
    public const int MaxDescriptionLength = 1000;

    private static readonly TrackingEventType[] ManualEventTypes =
    [
        TrackingEventType.VehicleDeparted,
        TrackingEventType.LocationUpdated,
        TrackingEventType.ShipmentDelayed,
    ];

    public async Task<IReadOnlyList<ShipmentDto>> GetAllAsync(
        ShipmentStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = db.Shipments.AsNoTracking().WithDetails();
        if (status is not null)
        {
            query = query.Where(s => s.Status == status);
        }

        var shipments = await query
            .OrderByDescending(s => s.StartedAt)
            .ThenByDescending(s => s.Id)
            .ToListAsync(cancellationToken);
        return shipments.Select(s => s.ToDto()).ToList();
    }

    public async Task<ShipmentDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var shipment = await db.Shipments.AsNoTracking().WithDetails()
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Shipment), id);
        return shipment.ToDto();
    }

    public async Task<IReadOnlyList<TrackingEventDto>> GetEventsAsync(
        int shipmentId,
        CancellationToken cancellationToken = default)
    {
        if (!await db.Shipments.AnyAsync(s => s.Id == shipmentId, cancellationToken))
        {
            throw new NotFoundException(nameof(Shipment), shipmentId);
        }

        var events = await db.TrackingEvents.AsNoTracking()
            .Where(e => e.ShipmentId == shipmentId)
            .OrderBy(e => e.Timestamp)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
        return events.Select(e => e.ToDto()).ToList();
    }

    /// <summary>Starts the shipment of an Assigned order: creates the shipment + ShipmentStarted event.</summary>
    public async Task<ShipmentDto> StartShipmentAsync(int transportOrderId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        var order = await db.TransportOrders
            .Include(o => o.AssignedVehicle)
            .Include(o => o.Shipment)
            .FirstOrDefaultAsync(o => o.Id == transportOrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(TransportOrder), transportOrderId);

        order.EnsureCanStartShipment();
        var vehicle = order.AssignedVehicle!;

        if (!vehicle.IsInService)
        {
            throw new BusinessRuleViolationException(
                BusinessRuleIds.VehicleNotInService,
                $"Vehicle {vehicle.RegistrationNumber} is {vehicle.Status} and cannot start a shipment.");
        }

        var otherShipment = await db.Shipments.AsNoTracking()
            .Include(s => s.TransportOrder)
            .FirstOrDefaultAsync(
                s => s.VehicleId == vehicle.Id && s.Status == ShipmentStatus.InTransit,
                cancellationToken);
        if (otherShipment is not null)
        {
            throw new BusinessRuleViolationException(
                BusinessRuleIds.NoOverlappingReservations,
                $"Vehicle {vehicle.RegistrationNumber} is still in transit with transport order {otherShipment.TransportOrder?.OrderNumber}.");
        }

        var now = timeProvider.UtcNow();
        order.StartShipment(now);

        var shipment = new Shipment
        {
            TransportOrderId = order.Id,
            TransportOrder = order,
            VehicleId = vehicle.Id,
            Vehicle = vehicle,
            Status = ShipmentStatus.InTransit,
            StartedAt = now,
        };
        shipment.TrackingEvents.Add(new TrackingEvent
        {
            EventType = TrackingEventType.ShipmentStarted,
            Location = order.Origin,
            Description = $"Shipment started for transport order {order.OrderNumber} with vehicle {vehicle.RegistrationNumber}.",
            Timestamp = now,
        });
        db.Shipments.Add(shipment);

        vehicle.Status = VehicleStatus.InTransit;
        vehicle.Touch(now);

        await PersistenceGuard.SaveAndCommitAsync(db, transaction, cancellationToken);

        logger.LogInformation(
            "Shipment {ShipmentId} started for transport order {OrderNumber} (id {OrderId}) with vehicle {RegistrationNumber}",
            shipment.Id, order.OrderNumber, order.Id, vehicle.RegistrationNumber);
        return shipment.ToDto();
    }

    public async Task<TrackingEventDto> AddEventAsync(
        int shipmentId,
        AddTrackingEventRequest request,
        CancellationToken cancellationToken = default) =>
        (await RegisterEventAsync(shipmentId, request, cancellationToken)).Event;

    public async Task<TrackingEventRegistrationResult> RegisterEventAsync(
        int shipmentId,
        AddTrackingEventRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var shipment = await db.Shipments.FirstOrDefaultAsync(s => s.Id == shipmentId, cancellationToken)
            ?? throw new NotFoundException(nameof(Shipment), shipmentId);

        var errors = new ValidationErrors()
            .Required("location", request.Location, MaxLocationLength)
            .MaxLength("description", request.Description, MaxDescriptionLength);
        if (request.EventType is null)
        {
            errors.Add("eventType", "The eventType field is required.");
        }
        else if (!ManualEventTypes.Contains(request.EventType.Value))
        {
            errors.Add(
                "eventType",
                $"Event type {request.EventType} is recorded by the system. Allowed values: {string.Join(", ", ManualEventTypes)}.");
        }

        if (request.EventType == TrackingEventType.ShipmentDelayed && request.Timestamp is null)
        {
            errors.Add("timestamp", "A timestamp is required for ShipmentDelayed events.");
        }

        errors.ThrowIfAny();

        if (shipment.Status != ShipmentStatus.InTransit)
        {
            throw new InvalidStatusTransitionException(
                $"Tracking events can be added only to shipments in transit; shipment {shipment.Id} is {shipment.Status}.");
        }

        var eventType = request.EventType!.Value;
        var location = request.Location!.Trim();
        var description = request.Description?.Trim() ?? string.Empty;
        var timestamp = request.Timestamp is { } ts ? UtcDateTime.Normalize(ts) : timeProvider.UtcNow();

        if (eventType == TrackingEventType.ShipmentDelayed)
        {
            await using var transaction = await db.BeginTransactionAsync(cancellationToken);

            var replay = await db.TrackingEvents.AsNoTracking()
                .FirstOrDefaultAsync(
                    e => e.ShipmentId == shipment.Id
                        && e.EventType == eventType
                        && e.Location == location
                        && e.Description == description
                        && e.Timestamp == timestamp,
                    cancellationToken);
            if (replay is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new TrackingEventRegistrationResult(replay.ToDto(), Created: false);
            }

            var delayedEvent = new TrackingEvent
            {
                ShipmentId = shipment.Id,
                EventType = eventType,
                Location = location,
                Description = description,
                Timestamp = timestamp,
            };
            db.TrackingEvents.Add(delayedEvent);

            var hasOpenAlert = await db.DelayAlerts.AnyAsync(
                a => a.TransportOrderId == shipment.TransportOrderId && a.Status == DelayAlertStatus.Open,
                cancellationToken);
            if (!hasOpenAlert)
            {
                db.DelayAlerts.Add(new DelayAlert
                {
                    TransportOrderId = shipment.TransportOrderId,
                    ShipmentId = shipment.Id,
                    SourceEvent = delayedEvent,
                    Description = string.IsNullOrWhiteSpace(description) ? "Shipment delay reported" : description,
                    Date = timestamp,
                    Status = DelayAlertStatus.Open,
                });
            }

            await PersistenceGuard.SaveAndCommitAsync(db, transaction, cancellationToken);

            logger.LogInformation(
                "Tracking event {EventType} recorded for shipment {ShipmentId} at {Location}",
                delayedEvent.EventType, shipment.Id, delayedEvent.Location);
            return new TrackingEventRegistrationResult(delayedEvent.ToDto(), Created: true);
        }

        var trackingEvent = new TrackingEvent
        {
            ShipmentId = shipment.Id,
            EventType = eventType,
            Location = location,
            Description = description,
            Timestamp = timestamp,
        };
        db.TrackingEvents.Add(trackingEvent);
        await PersistenceGuard.SaveAsync(db, cancellationToken);

        logger.LogInformation(
            "Tracking event {EventType} recorded for shipment {ShipmentId} at {Location}",
            trackingEvent.EventType, shipment.Id, trackingEvent.Location);
        return new TrackingEventRegistrationResult(trackingEvent.ToDto(), Created: true);
    }

    /// <summary>
    /// Delivers the shipment: ShipmentDelivered event, shipment/order → Delivered, reservation → Completed,
    /// vehicle → Available (or Reserved when other active reservations remain).
    /// </summary>
    public async Task<ShipmentDto> DeliverAsync(
        int shipmentId,
        DeliverShipmentRequest? request,
        CancellationToken cancellationToken = default)
    {
        new ValidationErrors()
            .MaxLength("location", request?.Location, MaxLocationLength)
            .MaxLength("description", request?.Description, MaxDescriptionLength)
            .ThrowIfAny();

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        var shipment = await db.Shipments.WithDetails()
            .FirstOrDefaultAsync(s => s.Id == shipmentId, cancellationToken)
            ?? throw new NotFoundException(nameof(Shipment), shipmentId);

        if (shipment.Status != ShipmentStatus.InTransit)
        {
            throw new InvalidStatusTransitionException(
                $"Shipment {shipment.Id} cannot be delivered in status {shipment.Status}.");
        }

        var order = shipment.TransportOrder!;
        var vehicle = shipment.Vehicle!;
        var now = timeProvider.UtcNow();
        var openAlert = await db.DelayAlerts.SingleOrDefaultAsync(
            a => a.ShipmentId == shipment.Id && a.Status == DelayAlertStatus.Open,
            cancellationToken);

        order.MarkDelivered(now);
        shipment.Status = ShipmentStatus.Delivered;
        shipment.DeliveredAt = now;
        if (openAlert is not null)
        {
            openAlert.Status = DelayAlertStatus.Resolved;
        }
        shipment.TrackingEvents.Add(new TrackingEvent
        {
            ShipmentId = shipment.Id,
            EventType = TrackingEventType.ShipmentDelivered,
            Location = string.IsNullOrWhiteSpace(request?.Location) ? order.Destination : request.Location.Trim(),
            Description = string.IsNullOrWhiteSpace(request?.Description)
                ? $"Shipment delivered to consignee in {order.Destination}."
                : request.Description.Trim(),
            Timestamp = now,
        });

        var reservation = await db.VehicleReservations.FirstOrDefaultAsync(
            r => r.TransportOrderId == order.Id && r.Status == ReservationStatus.Active,
            cancellationToken);
        if (reservation is not null)
        {
            reservation.Status = ReservationStatus.Completed;
        }

        var hasOtherReservations = await db.HasOtherActiveReservationsAsync(
            vehicle.Id, reservation?.Id ?? 0, cancellationToken);
        vehicle.Status = hasOtherReservations ? VehicleStatus.Reserved : VehicleStatus.Available;
        vehicle.Touch(now);

        await PersistenceGuard.SaveAndCommitAsync(db, transaction, cancellationToken);

        logger.LogInformation(
            "Shipment {ShipmentId} for transport order {OrderNumber} delivered; vehicle {RegistrationNumber} is now {VehicleStatus}",
            shipment.Id, order.OrderNumber, vehicle.RegistrationNumber, vehicle.Status);
        return shipment.ToDto();
    }
}

using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.Core.Interfaces;
using Tms.Core.Models;

namespace Tms.Core.Services;

/// <summary>Transport order CRUD and lifecycle operations (approve, cancel).</summary>
public class TransportOrderService(ITmsDbContext db, TimeProvider timeProvider, ILogger<TransportOrderService> logger)
{
    public const int MaxNameLength = 200;
    public const int MaxCargoDescriptionLength = 500;
    public const int MaxCancellationReasonLength = 500;

    public async Task<IReadOnlyList<TransportOrderDto>> GetAllAsync(
        TransportOrderStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = db.TransportOrders.AsNoTracking().WithDetails();
        if (status is not null)
        {
            query = query.Where(o => o.Status == status);
        }

        var orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .ToListAsync(cancellationToken);

        return orders.Select(o => o.ToDto()).ToList();
    }

    public async Task<TransportOrderDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var order = await db.TransportOrders.AsNoTracking().WithDetails()
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(TransportOrder), id);
        return order.ToDto();
    }

    public async Task<TransportOrderDto> CreateAsync(
        SaveTransportOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        var data = Validate(request);
        var now = timeProvider.UtcNow();

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var order = new TransportOrder
        {
            OrderNumber = await GenerateOrderNumberAsync(now, cancellationToken),
            CustomerName = data.CustomerName,
            Origin = data.Origin,
            Destination = data.Destination,
            CargoDescription = data.CargoDescription,
            CargoWeightKg = data.CargoWeightKg,
            DistanceKm = data.DistanceKm,
            PlannedPickupDate = data.PlannedPickupDate,
            PlannedDeliveryDate = data.PlannedDeliveryDate,
            Status = TransportOrderStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.TransportOrders.Add(order);
        await PersistenceGuard.SaveAndCommitAsync(db, transaction, cancellationToken);

        logger.LogInformation(
            "Transport order {OrderNumber} (id {OrderId}) created for customer {CustomerName}",
            order.OrderNumber, order.Id, order.CustomerName);
        return order.ToDto();
    }

    public async Task<TransportOrderDto> UpdateAsync(
        int id,
        SaveTransportOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        var order = await LoadAsync(id, cancellationToken);
        var data = Validate(request);

        order.UpdateDetails(
            data.CustomerName,
            data.Origin,
            data.Destination,
            data.CargoDescription,
            data.CargoWeightKg,
            data.DistanceKm,
            data.PlannedPickupDate,
            data.PlannedDeliveryDate,
            timeProvider.UtcNow());
        await PersistenceGuard.SaveAsync(db, cancellationToken);

        logger.LogInformation("Transport order {OrderNumber} (id {OrderId}) updated", order.OrderNumber, order.Id);
        return order.ToDto();
    }

    public async Task<TransportOrderDto> ApproveAsync(int id, CancellationToken cancellationToken = default)
    {
        var order = await LoadAsync(id, cancellationToken);
        order.Approve(timeProvider.UtcNow());
        await PersistenceGuard.SaveAsync(db, cancellationToken);

        logger.LogInformation("Transport order {OrderNumber} (id {OrderId}) approved", order.OrderNumber, order.Id);
        return order.ToDto();
    }

    /// <summary>BR-005: cancels a Draft/Approved/Assigned order and releases its active reservation.</summary>
    public async Task<TransportOrderDto> CancelAsync(
        int id,
        CancelTransportOrderRequest? request,
        CancellationToken cancellationToken = default)
    {
        new ValidationErrors()
            .MaxLength("reason", request?.Reason, MaxCancellationReasonLength)
            .ThrowIfAny();

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var order = await LoadAsync(id, cancellationToken);
        var now = timeProvider.UtcNow();
        order.Cancel(request?.Reason, now);

        var reservation = await db.VehicleReservations
            .Include(r => r.Vehicle)
            .FirstOrDefaultAsync(
                r => r.TransportOrderId == order.Id && r.Status == ReservationStatus.Active,
                cancellationToken);

        if (reservation is not null)
        {
            reservation.Status = ReservationStatus.Released;
            reservation.ReleasedAt = now;

            var vehicle = reservation.Vehicle!;
            if (vehicle.Status == VehicleStatus.Reserved &&
                !await db.HasOtherActiveReservationsAsync(vehicle.Id, reservation.Id, cancellationToken))
            {
                vehicle.Status = VehicleStatus.Available;
            }

            vehicle.Touch(now);
        }

        await PersistenceGuard.SaveAndCommitAsync(db, transaction, cancellationToken);

        logger.LogInformation(
            "Transport order {OrderNumber} (id {OrderId}) cancelled; reservation released: {ReservationReleased}; reason: {Reason}",
            order.OrderNumber, order.Id, reservation is not null, order.CancellationReason);
        return order.ToDto();
    }

    private async Task<TransportOrder> LoadAsync(int id, CancellationToken cancellationToken) =>
        await db.TransportOrders.WithDetails().FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
        ?? throw new NotFoundException(nameof(TransportOrder), id);

    private async Task<string> GenerateOrderNumberAsync(DateTime now, CancellationToken cancellationToken)
    {
        var prefix = $"TO-{now.Year.ToString(CultureInfo.InvariantCulture)}-";
        var numbers = await db.TransportOrders
            .Where(o => o.OrderNumber.StartsWith(prefix))
            .Select(o => o.OrderNumber)
            .ToListAsync(cancellationToken);

        var max = numbers
            .Select(n => int.TryParse(n.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var x) ? x : 0)
            .DefaultIfEmpty(0)
            .Max();

        return prefix + (max + 1).ToString("D4", CultureInfo.InvariantCulture);
    }

    private static ValidatedOrder Validate(SaveTransportOrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new ValidationErrors()
            .Required("customerName", request.CustomerName, MaxNameLength)
            .Required("origin", request.Origin, MaxNameLength)
            .Required("destination", request.Destination, MaxNameLength)
            .Required("cargoDescription", request.CargoDescription, MaxCargoDescriptionLength)
            .Positive("cargoWeightKg", request.CargoWeightKg)
            .Positive("distanceKm", request.DistanceKm);

        if (request.PlannedPickupDate is null)
        {
            errors.Add("plannedPickupDate", "The plannedPickupDate field is required.");
        }

        if (request.PlannedDeliveryDate is null)
        {
            errors.Add("plannedDeliveryDate", "The plannedDeliveryDate field is required.");
        }

        DateTime pickup = default, delivery = default;
        if (request.PlannedPickupDate is { } p && request.PlannedDeliveryDate is { } d)
        {
            pickup = UtcDateTime.Normalize(p);
            delivery = UtcDateTime.Normalize(d);
            if (delivery <= pickup)
            {
                errors.Add(
                    "plannedDeliveryDate",
                    "The planned delivery date must be later than the planned pickup date.",
                    BusinessRuleIds.DeliveryAfterPickup);
            }
        }

        errors.ThrowIfAny();

        return new ValidatedOrder(
            request.CustomerName!.Trim(),
            request.Origin!.Trim(),
            request.Destination!.Trim(),
            request.CargoDescription!.Trim(),
            request.CargoWeightKg,
            request.DistanceKm,
            pickup,
            delivery);
    }

    private sealed record ValidatedOrder(
        string CustomerName,
        string Origin,
        string Destination,
        string CargoDescription,
        decimal CargoWeightKg,
        decimal DistanceKm,
        DateTime PlannedPickupDate,
        DateTime PlannedDeliveryDate);
}

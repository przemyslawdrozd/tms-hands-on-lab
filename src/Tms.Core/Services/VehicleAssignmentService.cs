using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.Core.Interfaces;
using Tms.Core.Models;

namespace Tms.Core.Services;

/// <summary>Vehicle assignment and availability search.</summary>
public class VehicleAssignmentService(
    ITmsDbContext db,
    TimeProvider timeProvider,
    ILogger<VehicleAssignmentService> logger)
{
    /// <summary>
    /// Assigns a vehicle to an Approved order inside a transaction: creates an Active reservation
    /// [PlannedPickupDate, PlannedDeliveryDate), moves the order to Assigned, the vehicle to Reserved
    /// (if Available) and increments the vehicle's concurrency token.
    /// </summary>
    public async Task<TransportOrderDto> AssignVehicleAsync(
        int transportOrderId,
        AssignVehicleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.VehicleId <= 0)
        {
            throw new RequestValidationException(null, "vehicleId", "The vehicleId field is required.");
        }

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        var order = await db.TransportOrders.WithDetails()
            .FirstOrDefaultAsync(o => o.Id == transportOrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(TransportOrder), transportOrderId);
        var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == request.VehicleId, cancellationToken)
            ?? throw new NotFoundException(nameof(Vehicle), request.VehicleId);

        order.EnsureCanAssignVehicle();
        EnsureVehicleInService(vehicle);
        EnsureCapacity(vehicle, order);
        await EnsureNoOverlapAsync(vehicle, order, cancellationToken);

        var now = timeProvider.UtcNow();
        order.AssignVehicle(vehicle, now);
        db.VehicleReservations.Add(new VehicleReservation
        {
            VehicleId = vehicle.Id,
            TransportOrderId = order.Id,
            StartsAt = order.PlannedPickupDate,
            EndsAt = order.PlannedDeliveryDate,
            Status = ReservationStatus.Active,
            CreatedAt = now,
        });

        if (vehicle.Status == VehicleStatus.Available)
        {
            vehicle.Status = VehicleStatus.Reserved;
        }

        vehicle.Touch(now);

        await PersistenceGuard.SaveAndCommitAsync(db, transaction, cancellationToken);

        logger.LogInformation(
            "Vehicle {RegistrationNumber} (id {VehicleId}) assigned to transport order {OrderNumber} (id {OrderId}) for {StartsAt:o} - {EndsAt:o}",
            vehicle.RegistrationNumber, vehicle.Id, order.OrderNumber, order.Id,
            order.PlannedPickupDate, order.PlannedDeliveryDate);
        return order.ToDto();
    }

    /// <summary>Vehicles that are in service, have enough capacity and no overlapping Active reservation.</summary>
    public async Task<IReadOnlyList<VehicleDto>> GetAvailableVehiclesAsync(
        DateTime? from,
        DateTime? to,
        decimal? minCapacityKg,
        CancellationToken cancellationToken = default)
    {
        var errors = new ValidationErrors();
        if (from is null)
        {
            errors.Add("from", "The from parameter is required when transportOrderId is not specified.");
        }

        if (to is null)
        {
            errors.Add("to", "The to parameter is required when transportOrderId is not specified.");
        }

        if (from is { } f && to is { } t && UtcDateTime.Normalize(t) <= UtcDateTime.Normalize(f))
        {
            errors.Add("to", "The to parameter must be later than from.", BusinessRuleIds.DeliveryAfterPickup);
        }

        if (minCapacityKg is < 0)
        {
            errors.Add("minCapacityKg", "The minCapacityKg parameter must not be negative.", BusinessRuleIds.PositiveValues);
        }

        errors.ThrowIfAny();

        return await FindAvailableAsync(
            UtcDateTime.Normalize(from!.Value),
            UtcDateTime.Normalize(to!.Value),
            minCapacityKg ?? 0,
            excludedOrderId: null,
            cancellationToken);
    }

    public async Task<IReadOnlyList<VehicleDto>> GetAvailableVehiclesForOrderAsync(
        int transportOrderId,
        CancellationToken cancellationToken = default)
    {
        var order = await db.TransportOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == transportOrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(TransportOrder), transportOrderId);

        return await FindAvailableAsync(
            order.PlannedPickupDate,
            order.PlannedDeliveryDate,
            order.CargoWeightKg,
            order.Id,
            cancellationToken);
    }

    private async Task<IReadOnlyList<VehicleDto>> FindAvailableAsync(
        DateTime from,
        DateTime to,
        decimal minCapacityKg,
        int? excludedOrderId,
        CancellationToken cancellationToken)
    {
        var busyVehicleIds = await db.VehicleReservations.AsNoTracking()
            .Where(r => r.Status == ReservationStatus.Active
                        && r.StartsAt < to
                        && from < r.EndsAt
                        && (excludedOrderId == null || r.TransportOrderId != excludedOrderId))
            .Select(r => r.VehicleId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var candidates = await db.Vehicles.AsNoTracking()
            .Where(v => v.Status != VehicleStatus.Maintenance && v.Status != VehicleStatus.OutOfService)
            .Where(v => !busyVehicleIds.Contains(v.Id))
            .ToListAsync(cancellationToken);

        // Decimal comparison/ordering is done in memory (EF Core SQLite stores decimals as TEXT).
        return candidates
            .Where(v => v.MaxCapacityKg >= minCapacityKg)
            .OrderBy(v => v.MaxCapacityKg)
            .ThenBy(v => v.RegistrationNumber, StringComparer.Ordinal)
            .Select(v => v.ToDto())
            .ToList();
    }

    /// <summary>The vehicle must be in service.</summary>
    private static void EnsureVehicleInService(Vehicle vehicle)
    {
        if (!vehicle.IsInService)
        {
            throw new BusinessRuleViolationException(
                BusinessRuleIds.VehicleNotInService,
                $"Vehicle {vehicle.RegistrationNumber} is {vehicle.Status} and cannot be assigned.");
        }
    }

    /// <summary>The cargo must fit the vehicle capacity.</summary>
    private static void EnsureCapacity(Vehicle vehicle, TransportOrder order)
    {
        if (order.CargoWeightKg > vehicle.MaxCapacityKg)
        {
            throw new BusinessRuleViolationException(
                BusinessRuleIds.VehicleCapacity,
                FormattableString.Invariant(
                    $"Cargo weight {order.CargoWeightKg:0.##} kg exceeds the capacity of vehicle {vehicle.RegistrationNumber} ({vehicle.MaxCapacityKg:0.##} kg)."));
        }
    }

    /// <summary>No overlapping active reservations (application-level check; the DB trigger and concurrency token are the safety net).</summary>
    private async Task EnsureNoOverlapAsync(Vehicle vehicle, TransportOrder order, CancellationToken cancellationToken)
    {
        var conflict = await db.VehicleReservations.AsNoTracking()
            .Include(r => r.TransportOrder)
            .Where(r => r.VehicleId == vehicle.Id
                        && r.Status == ReservationStatus.Active
                        && r.StartsAt < order.PlannedDeliveryDate
                        && order.PlannedPickupDate < r.EndsAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (conflict is not null)
        {
            throw new BusinessRuleViolationException(
                BusinessRuleIds.NoOverlappingReservations,
                $"Vehicle {vehicle.RegistrationNumber} already has an active reservation for transport order " +
                $"{conflict.TransportOrder?.OrderNumber} overlapping the requested period.");
        }
    }
}

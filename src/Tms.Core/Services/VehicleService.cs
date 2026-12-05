using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.Core.Interfaces;
using Tms.Core.Models;

namespace Tms.Core.Services;

/// <summary>Fleet management: vehicle CRUD and reservation history.</summary>
public class VehicleService(ITmsDbContext db, TimeProvider timeProvider, ILogger<VehicleService> logger)
{
    public const int MaxRegistrationNumberLength = 20;
    public const int MaxNameLength = 100;

    public async Task<IReadOnlyList<VehicleDto>> GetAllAsync(
        VehicleStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = db.Vehicles.AsNoTracking();
        if (status is not null)
        {
            query = query.Where(v => v.Status == status);
        }

        var vehicles = await query.OrderBy(v => v.RegistrationNumber).ToListAsync(cancellationToken);
        return vehicles.Select(v => v.ToDto()).ToList();
    }

    public async Task<VehicleDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var vehicle = await db.Vehicles.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Vehicle), id);
        return vehicle.ToDto();
    }

    public async Task<IReadOnlyList<VehicleReservationDto>> GetReservationsAsync(
        int vehicleId,
        CancellationToken cancellationToken = default)
    {
        if (!await db.Vehicles.AnyAsync(v => v.Id == vehicleId, cancellationToken))
        {
            throw new NotFoundException(nameof(Vehicle), vehicleId);
        }

        var reservations = await db.VehicleReservations.AsNoTracking()
            .Include(r => r.TransportOrder)
            .Where(r => r.VehicleId == vehicleId)
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);

        return reservations.Select(r => r.ToDto()).ToList();
    }

    public async Task<VehicleDto> CreateAsync(CreateVehicleRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = ValidateCommon(
            request.RegistrationNumber, request.Manufacturer, request.Model, request.VehicleType, request.MaxCapacityKg);
        await ValidateUniqueRegistrationAsync(errors, request.RegistrationNumber, null, cancellationToken);
        errors.ThrowIfAny();

        var now = timeProvider.UtcNow();
        var vehicle = new Vehicle
        {
            RegistrationNumber = NormalizeRegistration(request.RegistrationNumber!),
            Manufacturer = request.Manufacturer!.Trim(),
            Model = request.Model!.Trim(),
            VehicleType = request.VehicleType!.Value,
            MaxCapacityKg = request.MaxCapacityKg,
            Status = VehicleStatus.Available,
            Version = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Vehicles.Add(vehicle);
        await PersistenceGuard.SaveAsync(db, cancellationToken);

        logger.LogInformation(
            "Vehicle {RegistrationNumber} (id {VehicleId}, {VehicleType}, {MaxCapacityKg} kg) created",
            vehicle.RegistrationNumber, vehicle.Id, vehicle.VehicleType, vehicle.MaxCapacityKg);
        return vehicle.ToDto();
    }

    /// <summary>
    /// Manual vehicle update. Status may be set only to Available / Maintenance / OutOfService
    /// (Reserved and InTransit are system-managed and accepted only when unchanged).
    /// </summary>
    public async Task<VehicleDto> UpdateAsync(
        int id,
        UpdateVehicleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Vehicle), id);

        var errors = ValidateCommon(
            request.RegistrationNumber, request.Manufacturer, request.Model, request.VehicleType, request.MaxCapacityKg);
        if (request.Status is null)
        {
            errors.Add("status", "The status field is required.");
        }
        else if (request.Status is VehicleStatus.Reserved or VehicleStatus.InTransit && request.Status != vehicle.Status)
        {
            errors.Add("status", $"Status {request.Status} is managed by the system and cannot be set manually.");
        }

        await ValidateUniqueRegistrationAsync(errors, request.RegistrationNumber, vehicle.Id, cancellationToken);
        errors.ThrowIfAny();

        var newStatus = request.Status!.Value;
        var activeReservations = await db.VehicleReservations
            .Include(r => r.TransportOrder)
            .Where(r => r.VehicleId == vehicle.Id && r.Status == ReservationStatus.Active)
            .ToListAsync(cancellationToken);

        if (newStatus != vehicle.Status)
        {
            var hasCommitments = vehicle.Status is VehicleStatus.InTransit or VehicleStatus.Reserved
                                 || activeReservations.Count > 0;
            if (hasCommitments && newStatus is VehicleStatus.Maintenance or VehicleStatus.OutOfService)
            {
                throw new BusinessRuleViolationException(
                    BusinessRuleIds.VehicleNotInService,
                    $"Vehicle {vehicle.RegistrationNumber} is {vehicle.Status} with {activeReservations.Count} active reservation(s) " +
                    $"and cannot be set to {newStatus}.");
            }

            if (vehicle.Status is VehicleStatus.InTransit or VehicleStatus.Reserved)
            {
                throw new InvalidStatusTransitionException(
                    $"Vehicle {vehicle.RegistrationNumber} status {vehicle.Status} is managed by the system and cannot be changed to {newStatus} manually.");
            }
        }

        var heaviest = activeReservations
            .Where(r => r.TransportOrder is not null && r.TransportOrder.CargoWeightKg > request.MaxCapacityKg)
            .Select(r => r.TransportOrder!)
            .FirstOrDefault();
        if (heaviest is not null)
        {
            throw new BusinessRuleViolationException(
                BusinessRuleIds.VehicleCapacity,
                FormattableString.Invariant(
                    $"Capacity {request.MaxCapacityKg:0.##} kg is below the cargo weight {heaviest.CargoWeightKg:0.##} kg of reserved transport order {heaviest.OrderNumber}."));
        }

        var previousStatus = vehicle.Status;
        vehicle.RegistrationNumber = NormalizeRegistration(request.RegistrationNumber!);
        vehicle.Manufacturer = request.Manufacturer!.Trim();
        vehicle.Model = request.Model!.Trim();
        vehicle.VehicleType = request.VehicleType!.Value;
        vehicle.MaxCapacityKg = request.MaxCapacityKg;
        vehicle.Status = newStatus;
        vehicle.Touch(timeProvider.UtcNow());

        await PersistenceGuard.SaveAndCommitAsync(db, transaction, cancellationToken);

        logger.LogInformation(
            "Vehicle {RegistrationNumber} (id {VehicleId}) updated; status {PreviousStatus} -> {Status}",
            vehicle.RegistrationNumber, vehicle.Id, previousStatus, vehicle.Status);
        return vehicle.ToDto();
    }

    private static ValidationErrors ValidateCommon(
        string? registrationNumber,
        string? manufacturer,
        string? model,
        VehicleType? vehicleType,
        decimal maxCapacityKg)
    {
        var errors = new ValidationErrors()
            .Required("registrationNumber", registrationNumber, MaxRegistrationNumberLength)
            .Required("manufacturer", manufacturer, MaxNameLength)
            .Required("model", model, MaxNameLength)
            .Positive("maxCapacityKg", maxCapacityKg);

        if (vehicleType is null || !Enum.IsDefined(vehicleType.Value))
        {
            errors.Add("vehicleType", "The vehicleType field is required.");
        }

        return errors;
    }

    private async Task ValidateUniqueRegistrationAsync(
        ValidationErrors errors,
        string? registrationNumber,
        int? excludedVehicleId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(registrationNumber))
        {
            return;
        }

        var normalized = NormalizeRegistration(registrationNumber);
        var exists = await db.Vehicles.AnyAsync(
            v => v.RegistrationNumber == normalized && (excludedVehicleId == null || v.Id != excludedVehicleId),
            cancellationToken);
        if (exists)
        {
            errors.Add("registrationNumber", $"A vehicle with registration number '{normalized}' already exists.");
        }
    }

    private static string NormalizeRegistration(string registrationNumber) =>
        registrationNumber.Trim().ToUpperInvariant();
}

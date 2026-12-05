using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tms.Core.Models;
using Tms.Infrastructure.Persistence;

namespace Tms.Infrastructure.Seed;

/// <summary>
/// Deterministic, idempotent seeder. Data comes from <c>database/seed-data/*.json</c> embedded into this assembly
/// (fixed ids, fixed UTC dates). Skipped when any vehicle or transport order already exists; runs in one transaction.
/// </summary>
public class TmsDataSeeder(TmsDbContext db, ILogger<TmsDataSeeder> logger)
{
    private const string ResourcePrefix = "Tms.Infrastructure.SeedData.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    /// <returns><c>true</c> when data was inserted, <c>false</c> when the database already contained data.</returns>
    public async Task<bool> SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Vehicles.AnyAsync(cancellationToken) || await db.TransportOrders.AnyAsync(cancellationToken))
        {
            logger.LogInformation("Seed skipped: database already contains vehicles or transport orders");
            return false;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        if (!await db.FreightRates.AnyAsync(cancellationToken))
        {
            db.FreightRates.AddRange(Load<FreightRateSeed>("freight-rates.json").Select(r => new FreightRate
            {
                Id = r.Id,
                VehicleType = r.VehicleType,
                RatePerKm = r.RatePerKm,
                Currency = r.Currency,
            }));
        }

        var vehicles = Load<VehicleSeed>("vehicles.json").Select(v => new Vehicle
        {
            Id = v.Id,
            RegistrationNumber = v.RegistrationNumber,
            Manufacturer = v.Manufacturer,
            Model = v.Model,
            VehicleType = v.VehicleType,
            MaxCapacityKg = v.MaxCapacityKg,
            Status = v.Status,
            Version = 1,
            CreatedAt = v.CreatedAt,
            UpdatedAt = v.UpdatedAt,
        }).ToList();
        db.Vehicles.AddRange(vehicles);
        await db.SaveChangesAsync(cancellationToken);

        var orders = Load<TransportOrderSeed>("transport-orders.json").Select(o => new TransportOrder
        {
            Id = o.Id,
            OrderNumber = o.OrderNumber,
            CustomerName = o.CustomerName,
            Origin = o.Origin,
            Destination = o.Destination,
            CargoDescription = o.CargoDescription,
            CargoWeightKg = o.CargoWeightKg,
            DistanceKm = o.DistanceKm,
            PlannedPickupDate = o.PlannedPickupDate,
            PlannedDeliveryDate = o.PlannedDeliveryDate,
            AssignedVehicleId = o.AssignedVehicleId,
            Status = o.Status,
            CancellationReason = o.CancellationReason,
            CreatedAt = o.CreatedAt,
            UpdatedAt = o.UpdatedAt,
        }).ToList();
        db.TransportOrders.AddRange(orders);
        await db.SaveChangesAsync(cancellationToken);

        db.VehicleReservations.AddRange(Load<VehicleReservationSeed>("vehicle-reservations.json").Select(r => new VehicleReservation
        {
            Id = r.Id,
            VehicleId = r.VehicleId,
            TransportOrderId = r.TransportOrderId,
            StartsAt = r.StartsAt,
            EndsAt = r.EndsAt,
            Status = r.Status,
            CreatedAt = r.CreatedAt,
            ReleasedAt = r.ReleasedAt,
        }));
        await db.SaveChangesAsync(cancellationToken);

        db.Shipments.AddRange(Load<ShipmentSeed>("shipments.json").Select(s => new Shipment
        {
            Id = s.Id,
            TransportOrderId = s.TransportOrderId,
            VehicleId = s.VehicleId,
            Status = s.Status,
            StartedAt = s.StartedAt,
            DeliveredAt = s.DeliveredAt,
        }));
        await db.SaveChangesAsync(cancellationToken);

        db.TrackingEvents.AddRange(Load<TrackingEventSeed>("tracking-events.json").Select(e => new TrackingEvent
        {
            Id = e.Id,
            ShipmentId = e.ShipmentId,
            EventType = e.EventType,
            Location = e.Location,
            Description = e.Description,
            Timestamp = e.Timestamp,
        }));

        var ordersById = orders.ToDictionary(o => o.Id);
        foreach (var s in Load<SettlementSeed>("settlements.json"))
        {
            // Amounts are derived with the same rounding rules as SettlementService to stay consistent.
            var order = ordersById[s.TransportOrderId];
            var charges = s.AdditionalCharges.Select(c => new AdditionalCharge
            {
                Id = c.Id,
                Description = c.Description,
                Amount = Settlement.RoundMoney(c.Amount),
            }).ToList();
            var baseCost = Settlement.RoundMoney(order.DistanceKm * s.RatePerKm);
            var chargesTotal = charges.Sum(c => c.Amount);

            db.Settlements.Add(new Settlement
            {
                Id = s.Id,
                TransportOrderId = s.TransportOrderId,
                DistanceKm = order.DistanceKm,
                RatePerKm = s.RatePerKm,
                BaseCost = baseCost,
                AdditionalChargesTotal = chargesTotal,
                TotalCost = baseCost + chargesTotal,
                Currency = Settlement.DefaultCurrency,
                CreatedAt = s.CreatedAt,
                AdditionalCharges = charges,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();

        logger.LogInformation(
            "Seed data inserted: {VehicleCount} vehicles, {OrderCount} transport orders",
            vehicles.Count, orders.Count);
        return true;
    }

    private static List<T> Load<T>(string fileName)
    {
        var resourceName = ResourcePrefix + fileName;
        using var stream = typeof(TmsDataSeeder).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded seed resource '{resourceName}' was not found.");
        return JsonSerializer.Deserialize<List<T>>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"Seed resource '{resourceName}' is empty.");
    }
}

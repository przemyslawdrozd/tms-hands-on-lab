using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tms.Core.DTOs;
using Tms.Core.Exceptions;
using Tms.Core.Interfaces;
using Tms.Core.Models;

namespace Tms.Core.Services;

/// <summary>Settlement of delivered transport orders.</summary>
public class SettlementService(ITmsDbContext db, TimeProvider timeProvider, ILogger<SettlementService> logger)
{
    public const int MaxChargeDescriptionLength = 200;

    public async Task<IReadOnlyList<SettlementDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var settlements = await db.Settlements.AsNoTracking().WithDetails()
            .OrderByDescending(s => s.CreatedAt)
            .ThenByDescending(s => s.Id)
            .ToListAsync(cancellationToken);
        return settlements.Select(s => s.ToDto()).ToList();
    }

    public async Task<SettlementDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var settlement = await db.Settlements.AsNoTracking().WithDetails()
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Settlement), id);
        return settlement.ToDto();
    }

    /// <summary>
    /// Creates the settlement atomically: BaseCost = round(DistanceKm × RatePerKm), charges rounded to 2 dp,
    /// TotalCost = BaseCost + Σ charges, currency PLN; order → Settled.
    /// </summary>
    public async Task<SettlementDto> CreateAsync(
        int transportOrderId,
        CreateSettlementRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        // Tracked so MarkSettled is persisted; Settlement is loaded for the SINGLE_SETTLEMENT check.
        var order = await db.TransportOrders
            .Include(o => o.AssignedVehicle)
            .Include(o => o.Settlement)
            .FirstOrDefaultAsync(o => o.Id == transportOrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(TransportOrder), transportOrderId);

        var charges = Validate(request);

        if (order.Settlement is not null)
        {
            throw new BusinessRuleViolationException(
                BusinessRuleIds.SingleSettlement,
                $"Transport order {order.OrderNumber} already has settlement {order.Settlement.Id}; it cannot be settled twice.");
        }

        order.EnsureCanBeSettled();

        var ratePerKm = request.RatePerKm ?? await GetDefaultRateAsync(order, cancellationToken);
        var baseCost = Settlement.RoundMoney(order.DistanceKm * ratePerKm);
        var chargesTotal = charges.Sum(c => c.Amount);
        var now = timeProvider.UtcNow();

        var settlement = new Settlement
        {
            TransportOrderId = order.Id,
            DistanceKm = order.DistanceKm,
            RatePerKm = ratePerKm,
            BaseCost = baseCost,
            AdditionalChargesTotal = chargesTotal,
            TotalCost = baseCost + chargesTotal,
            Currency = Settlement.DefaultCurrency,
            CreatedAt = now,
            AdditionalCharges = charges,
        };
        db.Settlements.Add(settlement);
        order.MarkSettled(now);

        await PersistenceGuard.SaveAndCommitAsync(db, transaction, cancellationToken);
        settlement.TransportOrder = order;

        logger.LogInformation(
            "Settlement {SettlementId} created for transport order {OrderNumber}: base {BaseCost} + charges {ChargesTotal} = {TotalCost} {Currency}",
            settlement.Id, order.OrderNumber, settlement.BaseCost, settlement.AdditionalChargesTotal,
            settlement.TotalCost, settlement.Currency);
        return settlement.ToDto();
    }

    private async Task<decimal> GetDefaultRateAsync(TransportOrder order, CancellationToken cancellationToken)
    {
        var vehicleType = order.AssignedVehicle?.VehicleType;
        var rate = vehicleType is null
            ? null
            : await db.FreightRates.AsNoTracking()
                .FirstOrDefaultAsync(r => r.VehicleType == vehicleType, cancellationToken);

        return rate?.RatePerKm ?? throw new RequestValidationException(
            BusinessRuleIds.PositiveValues,
            "ratePerKm",
            "No freight rate is configured for the assigned vehicle type; specify ratePerKm explicitly.");
    }

    private static List<AdditionalCharge> Validate(CreateSettlementRequest request)
    {
        var errors = new ValidationErrors();
        if (request.RatePerKm is { } rate)
        {
            errors.Positive("ratePerKm", rate);
        }

        var charges = new List<AdditionalCharge>();
        var items = request.AdditionalCharges ?? [];
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var prefix = $"additionalCharges[{i}]";
            if (item is null)
            {
                errors.Add(prefix, "The additional charge must not be null.");
                continue;
            }

            errors.Required($"{prefix}.description", item.Description, MaxChargeDescriptionLength);
            var amount = Settlement.RoundMoney(item.Amount);
            errors.Positive($"{prefix}.amount", amount);
            charges.Add(new AdditionalCharge { Description = item.Description?.Trim() ?? string.Empty, Amount = amount });
        }

        errors.ThrowIfAny();
        return charges;
    }
}

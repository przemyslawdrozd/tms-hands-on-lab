using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Tms.Core.Exceptions;
using Tms.Core.Interfaces;

namespace Tms.Core.Services;

/// <summary>Saves changes and translates database-level rule violations into business exceptions.</summary>
public static class PersistenceGuard
{
    public static async Task SaveAndCommitAsync(
        ITmsDbContext db,
        IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        await SaveAsync(db, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public static async Task SaveAsync(ITmsDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new BusinessRuleViolationException(
                BusinessRuleIds.NoOverlappingReservations,
                "The vehicle was modified concurrently by another operation. Reload the data and try again.",
                ex);
        }
        catch (DbUpdateException ex) when (Translate(ex) is { } translated)
        {
            throw translated;
        }
    }

    public static BusinessRuleViolationException? Translate(DbUpdateException exception)
    {
        var message = exception.InnerException?.Message ?? exception.Message;

        if (message.Contains(BusinessRuleIds.NoOverlappingReservations, StringComparison.Ordinal))
        {
            return new BusinessRuleViolationException(
                BusinessRuleIds.NoOverlappingReservations,
                "The vehicle already has an active reservation overlapping the requested period.",
                exception);
        }

        if (message.Contains("UNIQUE constraint failed: Settlements.TransportOrderId", StringComparison.Ordinal))
        {
            return new BusinessRuleViolationException(
                BusinessRuleIds.SingleSettlement,
                "A settlement already exists for this transport order.",
                exception);
        }

        return null;
    }
}

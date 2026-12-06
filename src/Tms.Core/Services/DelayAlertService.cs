using Microsoft.EntityFrameworkCore;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Interfaces;

namespace Tms.Core.Services;

public class DelayAlertService(ITmsDbContext db)
{
    public async Task<IReadOnlyList<DelayAlertDto>> GetActiveAsync(CancellationToken cancellationToken = default) =>
        await db.DelayAlerts.AsNoTracking()
            .Where(a => a.Status == DelayAlertStatus.Open)
            .OrderByDescending(a => a.Date)
            .ThenByDescending(a => a.Id)
            .Select(a => new DelayAlertDto(
                a.Id, a.TransportOrderId, a.ShipmentId, a.SourceEventId, a.Description, a.Date, a.Status))
            .ToListAsync(cancellationToken);
}

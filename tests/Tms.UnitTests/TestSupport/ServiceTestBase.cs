using Microsoft.Extensions.Logging.Abstractions;
using Tms.Core.DTOs;
using Tms.Core.Services;
using Tms.Infrastructure.Persistence;

namespace Tms.UnitTests.TestSupport;

/// <summary>
/// Base for service tests: a fresh SQLite in-memory database per test and a fixed clock.
/// Every service factory call uses a new DbContext (like a new HTTP request scope).
/// </summary>
public abstract class ServiceTestBase : IDisposable
{
    protected ServiceTestBase()
    {
        Db = new SqliteTestDatabase();
        Clock = new FixedTimeProvider(new DateTimeOffset(TestData.Now));
    }

    protected SqliteTestDatabase Db { get; }

    protected FixedTimeProvider Clock { get; }

    protected DateTime Now => Clock.GetUtcNow().UtcDateTime;

    protected TransportOrderService OrderService() =>
        new(Db.CreateContext(), Clock, NullLogger<TransportOrderService>.Instance);

    protected VehicleAssignmentService AssignmentService() =>
        new(Db.CreateContext(), Clock, NullLogger<VehicleAssignmentService>.Instance);

    protected ShipmentService ShipmentService() =>
        new(Db.CreateContext(), Clock, NullLogger<ShipmentService>.Instance);

    protected SettlementService SettlementService() =>
        new(Db.CreateContext(), Clock, NullLogger<SettlementService>.Instance);

    protected VehicleService VehicleService() =>
        new(Db.CreateContext(), Clock, NullLogger<VehicleService>.Instance);

    /// <summary>Fresh context for assertions (reads committed state from the database).</summary>
    protected TmsDbContext Query() => Db.CreateContext();

    protected Task<TransportOrderDto> AssignAsync(int orderId, int vehicleId) =>
        AssignmentService().AssignVehicleAsync(orderId, new AssignVehicleRequest { VehicleId = vehicleId });

    public void Dispose()
    {
        Db.Dispose();
        GC.SuppressFinalize(this);
    }
}

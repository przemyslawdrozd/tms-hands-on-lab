using System.Net;
using Microsoft.EntityFrameworkCore;
using Tms.Core;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.IntegrationTests.Infrastructure;

namespace Tms.IntegrationTests;

/// <summary>
/// Concurrent requests against the same SQLite file (BR-003 / BR-007 under contention).
/// Database: <b>empty</b> (migrated, no seed) — each test creates its own vehicle and orders.
/// </summary>
public sealed class ConcurrencyTests(EmptyTmsApiFactory factory) : IClassFixture<EmptyTmsApiFactory>
{
    private const int Rounds = 5;

    private readonly TmsApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task ParallelAssign_OverlappingOrdersToSameVehicle_ExactlyOneSucceeds()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var pickup = TmsApiClient.PlanningBase.AddDays(10 * round);
            var vehicle = await _api.CreateVehicleAsync();
            var orderA = await _api.CreateApprovedOrderAsync(pickup, pickup.AddDays(2));
            var orderB = await _api.CreateApprovedOrderAsync(pickup.AddDays(1), pickup.AddDays(3));

            // Separate clients → independent requests, DI scopes and DbContexts on the server.
            var clientA = new TmsApiClient(factory.CreateClient());
            var clientB = new TmsApiClient(factory.CreateClient());
            using var start = new ManualResetEventSlim(false);
            var taskA = Task.Run(async () => { start.Wait(); return await clientA.AssignRawAsync(orderA.Id, vehicle.Id); });
            var taskB = Task.Run(async () => { start.Wait(); return await clientB.AssignRawAsync(orderB.Id, vehicle.Id); });
            start.Set();
            var responses = await Task.WhenAll(taskA, taskB);

            var succeeded = responses.Where(r => r.StatusCode == HttpStatusCode.OK).ToList();
            var rejected = responses.Where(r => r.StatusCode != HttpStatusCode.OK).ToList();
            Assert.True(succeeded.Count == 1, $"Round {round}: expected exactly one success, got {string.Join(", ", responses.Select(r => (int)r.StatusCode))}");
            await ProblemAssert.HasProblemAsync(Assert.Single(rejected), HttpStatusCode.Conflict, BusinessRuleIds.NoOverlappingReservations);

            var winner = await TmsApiClient.ReadAsync<TransportOrderDto>(succeeded[0], HttpStatusCode.OK);
            var loserId = winner.Id == orderA.Id ? orderB.Id : orderA.Id;

            await using var db = factory.CreateDbContext();
            var active = await db.VehicleReservations.AsNoTracking()
                .Where(r => r.VehicleId == vehicle.Id && r.Status == ReservationStatus.Active)
                .ToListAsync();
            Assert.Equal(winner.Id, Assert.Single(active).TransportOrderId);
            Assert.Equal(TransportOrderStatus.Assigned, (await db.TransportOrders.SingleAsync(o => o.Id == winner.Id)).Status);
            var loser = await db.TransportOrders.AsNoTracking().SingleAsync(o => o.Id == loserId);
            Assert.Equal(TransportOrderStatus.Approved, loser.Status);
            Assert.Null(loser.AssignedVehicleId);
        }
    }

    [Fact]
    public async Task ParallelAssign_NonOverlappingOrdersToSameVehicle_BothSucceed()
    {
        var vehicle = await _api.CreateVehicleAsync();
        var pickup = TmsApiClient.PlanningBase.AddMonths(3);
        var orderA = await _api.CreateApprovedOrderAsync(pickup, pickup.AddDays(1));
        var orderB = await _api.CreateApprovedOrderAsync(pickup.AddDays(1), pickup.AddDays(2));

        var responses = await Task.WhenAll(
            new TmsApiClient(factory.CreateClient()).AssignRawAsync(orderA.Id, vehicle.Id),
            new TmsApiClient(factory.CreateClient()).AssignRawAsync(orderB.Id, vehicle.Id));

        foreach (var response in responses)
        {
            await TmsApiClient.AssertStatusAsync(response, HttpStatusCode.OK);
        }

        await using var db = factory.CreateDbContext();
        Assert.Equal(2, await db.VehicleReservations.CountAsync(r => r.VehicleId == vehicle.Id && r.Status == ReservationStatus.Active));
    }

    [Fact]
    public async Task ParallelSettlement_OfSameOrder_CreatesExactlyOneSettlement()
    {
        var (order, _, _) = await _api.CreateDeliveredOrderAsync();
        var request = new CreateSettlementRequest { RatePerKm = 4.5m };

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            new TmsApiClient(factory.CreateClient()).SettleRawAsync(order.Id, request)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var rejected in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await ProblemAssert.HasProblemAsync(rejected, HttpStatusCode.Conflict, BusinessRuleIds.SingleSettlement);
        }

        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.Settlements.CountAsync(s => s.TransportOrderId == order.Id));
    }
}

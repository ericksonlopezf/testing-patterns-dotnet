using NBomber.CSharp;
using SampleDomain.Application;
using SampleDomain.Domain.Orders;
using SampleDomain.Domain.Shared;
using SampleDomain.Infrastructure;

// ═══════════════════════════════════════════════════════════════════════════════
// CHAPTER 6: PERFORMANCE & LOAD TESTING WITH NBOMBER
//
// NBomber simulates concurrent users making requests.
// Unlike BenchmarkDotNet (micro-benchmarks), NBomber is for:
//   - Throughput testing: how many req/s can the service handle?
//   - Latency percentiles: p50, p95, p99
//   - Load testing: does it hold under sustained load?
//   - Spike testing: what happens when load doubles suddenly?
//
// We test OrderApplicationService directly (in-process) to isolate
// the domain logic performance, independent of HTTP or database latency.
// ═══════════════════════════════════════════════════════════════════════════════

Console.WriteLine("Chapter 6: Performance Testing with NBomber");
Console.WriteLine("============================================");

// ─── Setup shared state ───────────────────────────────────────────────────────

var repository = new InMemoryOrderRepository();
var emailService = new NoOpEmailService();
var inventoryService = new AlwaysAvailableInventoryService();
var service = new OrderApplicationService(repository, emailService, inventoryService);

// Pre-seed 1000 orders ready to submit
var orderIds = new List<Guid>();
for (int i = 0; i < 1000; i++)
{
    var order = Order.Create(Guid.NewGuid());
    order.AddLine(Guid.NewGuid(), $"Product {i}", 1, Money.Of(i + 1m, "USD"));
    repository.Seed(order);
    orderIds.Add(order.Id);
}

var orderIndex = 0;

// ─── Scenario 1: Submit Order throughput ──────────────────────────────────────

var submitScenario = Scenario.Create("submit_order", async context =>
{
    var index = Interlocked.Increment(ref orderIndex) % orderIds.Count;
    var orderId = orderIds[index];

    var result = await service.SubmitOrderAsync(
        new SubmitOrderCommand(orderId, $"user{index}@example.com"));

    return result.IsSuccess || result.Error.Code == "Order.AlreadySubmitted"
        ? Response.Ok()
        : Response.Fail<object>(message: result.Error.Description);
})
.WithLoadSimulations(
    Simulation.Inject(rate: 100, interval: TimeSpan.FromSeconds(1), during: TimeSpan.FromSeconds(10)),
    Simulation.Inject(rate: 500, interval: TimeSpan.FromSeconds(1), during: TimeSpan.FromSeconds(10))
);

// ─── Scenario 2: Read (FindAsync) throughput ─────────────────────────────────

var readIndex = 0;
var readScenario = Scenario.Create("find_order", async context =>
{
    var index = Interlocked.Increment(ref readIndex) % orderIds.Count;
    var order = await repository.FindAsync(orderIds[index]);

    return order is not null ? Response.Ok() : Response.Fail<object>(message: "Not found");
})
.WithLoadSimulations(
    Simulation.Inject(rate: 1000, interval: TimeSpan.FromSeconds(1), during: TimeSpan.FromSeconds(10))
);

// ─── Run ──────────────────────────────────────────────────────────────────────

NBomberRunner
    .RegisterScenarios(submitScenario, readScenario)
    .WithReportFileName("ch06_performance_report")
    .WithReportFolder("nbomber-results")
    .Run();

// ─── Stubs ────────────────────────────────────────────────────────────────────

sealed class NoOpEmailService : IEmailService
{
    public Task SendOrderConfirmationAsync(string emailAddress, Guid orderId, CancellationToken ct = default)
        => Task.CompletedTask;
}

sealed class AlwaysAvailableInventoryService : IInventoryService
{
    public Task<bool> IsAvailableAsync(Guid productId, int quantity, CancellationToken ct = default)
        => Task.FromResult(true);

    public Task ReserveAsync(Guid productId, int quantity, CancellationToken ct = default)
        => Task.CompletedTask;
}

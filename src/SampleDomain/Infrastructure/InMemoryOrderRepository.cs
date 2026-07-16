using SampleDomain.Application;
using SampleDomain.Domain.Orders;

namespace SampleDomain.Infrastructure;

/// <summary>
/// In-memory <see cref="IOrderRepository"/> — the canonical Fake implementation.
/// Used in Ch01 to demonstrate Fakes vs Stubs vs Mocks.
/// Thread-safe for concurrent test scenarios.
/// </summary>
public sealed class InMemoryOrderRepository : IOrderRepository
{
    private readonly Dictionary<Guid, Order> _store = [];

    public Task<Order?> FindAsync(Guid orderId, CancellationToken ct = default)
        => Task.FromResult(_store.GetValueOrDefault(orderId));

    public Task SaveAsync(Order order, CancellationToken ct = default)
    {
        _store[order.Id] = order;
        return Task.CompletedTask;
    }

    // ─── Test helpers ──────────────────────────────────────────────────────

    public int Count => _store.Count;
    public IReadOnlyCollection<Order> All => _store.Values;
    public void Clear() => _store.Clear();
    public void Seed(Order order) => _store[order.Id] = order;
}

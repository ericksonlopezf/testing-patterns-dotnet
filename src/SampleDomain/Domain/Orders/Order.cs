using EricksonLopez.SharedKernel.Domain;
using EricksonLopez.SharedKernel.Results;
using SampleDomain.Domain.Shared;

namespace SampleDomain.Domain.Orders;

public enum OrderStatus { Draft, Submitted, Cancelled }

public sealed record OrderLine(Guid ProductId, string ProductName, int Quantity, Money UnitPrice)
{
    public Money LineTotal => UnitPrice.Multiply(Quantity);
}

public sealed record OrderPlacedEvent(Guid OrderId, Guid CustomerId, decimal Total) : IDomainEvent;
public sealed record OrderCancelledEvent(Guid OrderId, string Reason) : IDomainEvent;

/// <summary>
/// Order aggregate — the central domain object for all testing pattern demonstrations.
/// </summary>
public sealed class Order : Entity<Guid>
{
    private readonly List<OrderLine> _lines = [];

    public Guid CustomerId { get; private init; }
    public OrderStatus Status { get; private set; } = OrderStatus.Draft;
    public string? CancellationReason { get; private set; }
    public DateTime CreatedAt { get; private init; }

    public IReadOnlyList<OrderLine> Lines => _lines.AsReadOnly();

    public Money Total => _lines
        .Select(l => l.LineTotal)
        .Aggregate(Money.Zero, (acc, m) => acc.Add(m).Value);

    // ─── Factory ──────────────────────────────────────────────────────────────

    public static Order Create(Guid customerId)
    {
        if (customerId == Guid.Empty)
            throw new ArgumentException("CustomerId cannot be empty.", nameof(customerId));

        return new Order
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            CreatedAt = DateTime.UtcNow
        };
    }

    // ─── Behaviour ────────────────────────────────────────────────────────────

    public Result AddLine(Guid productId, string productName, int quantity, Money unitPrice)
    {
        if (Status != OrderStatus.Draft)
            return Error.Validation("Order.NotDraft", "Lines can only be added to draft orders.");
        if (quantity <= 0)
            return Error.Validation("Order.InvalidQuantity", "Quantity must be positive.");

        _lines.Add(new OrderLine(productId, productName, quantity, unitPrice));
        return Result.Success();
    }

    public Result Submit()
    {
        if (Status != OrderStatus.Draft)
            return Error.Validation("Order.AlreadySubmitted", "Order is not in Draft status.");
        if (_lines.Count == 0)
            return Error.Validation("Order.NoLines", "Cannot submit an order with no lines.");

        Status = OrderStatus.Submitted;
        RaiseDomainEvent(new OrderPlacedEvent(Id, CustomerId, Total.Amount));
        return Result.Success();
    }

    public Result Cancel(string reason)
    {
        if (Status == OrderStatus.Cancelled)
            return Error.Validation("Order.AlreadyCancelled", "Order is already cancelled.");
        if (string.IsNullOrWhiteSpace(reason))
            return Error.Validation("Order.CancellationReasonRequired", "Cancellation reason is required.");

        Status = OrderStatus.Cancelled;
        CancellationReason = reason;
        RaiseDomainEvent(new OrderCancelledEvent(Id, reason));
        return Result.Success();
    }
}

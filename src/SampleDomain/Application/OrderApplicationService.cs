using EricksonLopez.SharedKernel.Results;
using SampleDomain.Domain.Orders;

namespace SampleDomain.Application;

// ─── Interfaces (the seams for test doubles) ──────────────────────────────────

public interface IOrderRepository
{
    Task<Order?> FindAsync(Guid orderId, CancellationToken ct = default);
    Task SaveAsync(Order order, CancellationToken ct = default);
}

public interface IEmailService
{
    Task SendOrderConfirmationAsync(string emailAddress, Guid orderId, CancellationToken ct = default);
}

public interface IInventoryService
{
    Task<bool> IsAvailableAsync(Guid productId, int quantity, CancellationToken ct = default);
    Task ReserveAsync(Guid productId, int quantity, CancellationToken ct = default);
}

// ─── Commands ─────────────────────────────────────────────────────────────────

public sealed record SubmitOrderCommand(Guid OrderId, string CustomerEmail);

// ─── Application Service ──────────────────────────────────────────────────────

/// <summary>
/// Orchestrates the order submission workflow.
/// This is the primary target for integration and test-double demonstrations.
/// </summary>
public sealed class OrderApplicationService(
    IOrderRepository repository,
    IEmailService emailService,
    IInventoryService inventoryService)
{
    public async Task<Result> SubmitOrderAsync(SubmitOrderCommand command, CancellationToken ct = default)
    {
        var order = await repository.FindAsync(command.OrderId, ct);
        if (order is null)
            return Error.NotFound("Order.NotFound", $"Order '{command.OrderId}' was not found.");

        // Check inventory for all lines
        foreach (var line in order.Lines)
        {
            var available = await inventoryService.IsAvailableAsync(line.ProductId, line.Quantity, ct);
            if (!available)
                return Error.Validation("Inventory.Insufficient",
                    $"Product '{line.ProductId}' has insufficient stock ({line.Quantity} requested).");
        }

        var submitResult = order.Submit();
        if (submitResult.IsFailure) return submitResult;

        // Reserve inventory and persist
        foreach (var line in order.Lines)
            await inventoryService.ReserveAsync(line.ProductId, line.Quantity, ct);

        await repository.SaveAsync(order, ct);

        // Fire-and-forget confirmation (non-critical)
        await emailService.SendOrderConfirmationAsync(command.CustomerEmail, order.Id, ct);

        return Result.Success();
    }

    public async Task<Result> CancelOrderAsync(Guid orderId, string reason, CancellationToken ct = default)
    {
        var order = await repository.FindAsync(orderId, ct);
        if (order is null)
            return Error.NotFound("Order.NotFound", $"Order '{orderId}' was not found.");

        var cancelResult = order.Cancel(reason);
        if (cancelResult.IsFailure) return cancelResult;

        await repository.SaveAsync(order, ct);
        return Result.Success();
    }
}
